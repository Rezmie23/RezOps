using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed partial class SqlLeaveStore
{
    public Task<ApprovalRoute?> FindRouteAsync(Guid employeeId, CancellationToken cancellationToken) =>
        database.ApprovalRoutes.AsNoTracking().SingleOrDefaultAsync(route =>
            database.Employees.Any(employee => employee.Id == employeeId && employee.DepartmentId == route.DepartmentId)
            && EmployeesInRole(Roles.Manager).Any(employee => employee.Id == route.ManagerId)
            && EmployeesInRole(Roles.HrAdministrator).Any(employee => employee.Id == route.HrId), cancellationToken);

    public async Task<LeaveResult> ExecuteForTaskAsync(ApprovalReviewer reviewer, Guid taskId,
        Func<ApprovalTask, CancellationToken, Task<LeaveResult>> decide, CancellationToken cancellationToken)
    {
        var target = await VisibleTasks(reviewer).Where(task => task.Id == taskId)
            .Select(task => new { task.ApplicationId, task.Application.EmployeeId }).SingleOrDefaultAsync(cancellationToken);
        if (target is null)
        {
            return LeaveResult.Failure(LeaveError.NotFound, "Approval task was not found.");
        }

        return await ExecuteLockedAsync(EmployeeLock(target.EmployeeId), async token =>
        {
            var application = await database.LeaveApplications.Include(entry => entry.ApprovalTasks)
                .Include(entry => entry.Allocations).AsSplitQuery()
                .SingleAsync(entry => entry.Id == target.ApplicationId, token);
            var task = application.ApprovalTasks.Single(entry => entry.Id == taskId);
            return await decide(task, token);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalQueueItem>> GetQueueAsync(ApprovalReviewer reviewer,
        CancellationToken cancellationToken) =>
        await VisibleTasks(reviewer).Where(task => task.Status == ApprovalTaskStatus.Pending)
            .OrderBy(task => task.EnabledAt).ThenBy(task => task.Id)
            .Select(task => new ApprovalQueueItem(task.Id, task.Application.Reference, task.Application.Employee.FullName,
                task.Application.LeaveType.Name, task.Application.StartDate, task.Application.EndDate,
                task.Application.Days, task.Stage))
            .ToListAsync(cancellationToken);

    public Task<ApprovalDetails?> GetDetailsAsync(ApprovalReviewer reviewer, Guid id,
        CancellationToken cancellationToken) =>
        VisibleTasks(reviewer).Where(task => task.Id == id)
            .Select(task => new ApprovalDetails(new ApprovalQueueItem(task.Id, task.Application.Reference,
                task.Application.Employee.FullName, task.Application.LeaveType.Name, task.Application.StartDate,
                task.Application.EndDate, task.Application.Days, task.Stage), task.Application.Reason, task.Status, task.ApplicationId,
                task.Application.ApprovalTasks.OrderBy(step => step.Stage)
                    .Select(step => new ApprovalProgress(step.Stage, step.Status, step.CompletedAt, step.Note)).ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ApprovalRouteOptions> GetOptionsAsync(CancellationToken cancellationToken)
    {
        var departments = await (
            from department in database.Departments
            join route in database.ApprovalRoutes on department.Id equals route.DepartmentId into routes
            from route in routes.DefaultIfEmpty()
            orderby department.Name
            select new DepartmentRouteDto(department.Id, department.Name, (Guid?)route.ManagerId, (Guid?)route.HrId)
        ).ToListAsync(cancellationToken);
        var managers = await GetApproversAsync(Roles.Manager, cancellationToken);
        var hr = await GetApproversAsync(Roles.HrAdministrator, cancellationToken);
        return new ApprovalRouteOptions(departments, managers, hr);
    }

    public Task<LeaveResult> ConfigureAsync(ApprovalRoute proposed, Guid actorUserId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ExecuteLockedAsync($"LeaveRoute:{proposed.DepartmentId:N}", async token =>
        {
            var department = await database.Departments.FindAsync([proposed.DepartmentId], token);
            var manager = await EmployeesInRole(Roles.Manager).Where(employee => employee.Id == proposed.ManagerId)
                .Select(employee => employee.FullName).SingleOrDefaultAsync(token);
            var hr = await EmployeesInRole(Roles.HrAdministrator).Where(employee => employee.Id == proposed.HrId)
                .Select(employee => employee.FullName).SingleOrDefaultAsync(token);
            if (department is null || manager is null || hr is null)
            {
                return LeaveResult.Failure(LeaveError.Invalid, "Select an existing department, Manager, and HR Administrator.");
            }

            var existing = await database.ApprovalRoutes.FindAsync([proposed.DepartmentId], token);
            if (existing is null)
            {
                database.ApprovalRoutes.Add(proposed);
                await AuditRouteAsync();
            }
            else if (existing.ManagerId != proposed.ManagerId || existing.HrId != proposed.HrId)
            {
                existing.Assign(proposed.ManagerId, proposed.HrId);
                await AuditRouteAsync();
            }

            await RouteExistingPendingAsync(proposed, actorUserId, now, token);
            return LeaveResult.Success(proposed.DepartmentId);

            Task AuditRouteAsync() => activityStore.WriteAuditAsync(actorUserId, null, proposed.DepartmentId,
                LeaveEventKind.RouteConfigured, now, $"{department.Name} · Manager {manager} · HR {hr}", token);
        }, cancellationToken);

    private async Task RouteExistingPendingAsync(ApprovalRoute route, Guid actorUserId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var candidates = database.LeaveApplications.Where(application =>
            application.Status == LeaveStatus.PendingApproval && !application.ApprovalTasks.Any()
            && application.EmployeeId != route.ManagerId && application.EmployeeId != route.HrId
            && database.Employees.Any(employee => employee.Id == application.EmployeeId
                && employee.DepartmentId == route.DepartmentId));
        var employeeIds = await candidates.Select(application => application.EmployeeId).Distinct()
            .OrderBy(id => id).ToListAsync(cancellationToken);

        foreach (var employeeId in employeeIds)
        {
            await AcquireLockAsync(EmployeeLock(employeeId), cancellationToken);
            var applications = await candidates.Where(application => application.EmployeeId == employeeId)
                .ToListAsync(cancellationToken);
            foreach (var application in applications)
            {
                if (application.TryStartApproval(route, now))
                {
                    database.ApprovalTasks.AddRange(application.ApprovalTasks);
                    await activity.ApplicationAsync(actorUserId, application, LeaveEventKind.Routed, now, cancellationToken);
                }
            }
        }
    }

    private IQueryable<ApprovalTask> VisibleTasks(ApprovalReviewer reviewer)
    {
        var managers = EmployeesInRole(Roles.Manager);
        var hr = EmployeesInRole(Roles.HrAdministrator);
        return database.ApprovalTasks.AsNoTracking().Where(task =>
            task.EnabledAt != null && task.AssigneeId != task.Application.EmployeeId
            && ((reviewer.IsManager && task.Stage == ApprovalStage.Manager
                    && managers.Any(employee => employee.Id == task.AssigneeId && employee.UserId == reviewer.UserId))
                || (reviewer.IsHr && task.Stage == ApprovalStage.Hr
                    && hr.Any(employee => employee.Id == task.AssigneeId && employee.UserId == reviewer.UserId))));
    }

    private IQueryable<Employee> EmployeesInRole(string roleName) =>
        from employee in database.Employees
        join membership in database.UserRoles on employee.UserId equals membership.UserId
        join role in database.Roles on membership.RoleId equals role.Id
        where role.Name == roleName
        select employee;

    private Task<List<ApproverDto>> GetApproversAsync(string role, CancellationToken cancellationToken) =>
        (from employee in EmployeesInRole(role)
         join user in database.Users on employee.UserId equals user.Id
         orderby employee.FullName, employee.Number
         select new ApproverDto(employee.Id, employee.FullName + " (" + employee.Number + ") · " + user.UserName))
        .ToListAsync(cancellationToken);

}
