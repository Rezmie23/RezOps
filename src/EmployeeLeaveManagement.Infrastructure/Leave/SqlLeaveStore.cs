using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed partial class SqlLeaveStore(FlowDbContext database, RecordLeaveActivity activity, ILeaveActivityStore activityStore)
    : ILeaveStore, ILeaveQueries, IApprovalStore, IApprovalQueries, IApprovalRoutes, ILeaveAdministration
{
    public async Task<LeaveResult> ExecuteForEmployeeAsync(Guid userId,
        Func<Guid, CancellationToken, Task<LeaveResult>> command, CancellationToken cancellationToken)
    {
        var employeeId = await FindEmployeeIdAsync(userId, cancellationToken);
        if (employeeId is null)
        {
            return LeaveResult.Failure(LeaveError.NotFound, "Employee profile was not found.");
        }

        return await ExecuteLockedAsync(EmployeeLock(employeeId.Value),
            token => command(employeeId.Value, token), cancellationToken);
    }

    private async Task<LeaveResult> ExecuteLockedAsync(string resource, Func<CancellationToken, Task<LeaveResult>> command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        // Serialize overlap and allowance checks with writes for this employee across app instances.
        try
        {
            await AcquireLockAsync(resource, cancellationToken);
            var result = await command(cancellationToken);
            if (result.Error is null)
            {
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        catch (SqlException exception) when (exception.Number == 51001)
        {
            return LeaveResult.Failure(LeaveError.Conflict, "Another leave operation is in progress. Try again.");
        }
    }

    private Task AcquireLockAsync(string resource, CancellationToken cancellationToken) =>
        database.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result IN (-1, -3) THROW 51001, 'Could not acquire employee leave lock.', 1;
            IF @result < 0 THROW 51002, 'Employee leave lock failed.', 1;
            """, cancellationToken);

    private static string EmployeeLock(Guid id) => $"EmployeeLeave:{id:N}";

    public Task<LeaveType?> FindTypeAsync(int id, CancellationToken cancellationToken) =>
        database.LeaveTypes.AsNoTracking().SingleOrDefaultAsync(type => type.Id == id, cancellationToken);

    public Task<bool> HasOverlapAsync(Guid employeeId, DateOnly start, DateOnly end, CancellationToken cancellationToken) =>
        database.LeaveApplications.AnyAsync(application => application.EmployeeId == employeeId
            && (application.Status == LeaveStatus.PendingApproval || application.Status == LeaveStatus.Approved)
            && application.StartDate <= end && application.EndDate >= start, cancellationToken);

    public async Task<IReadOnlySet<DateOnly>> GetHolidaysAsync(DateOnly start, DateOnly end,
        CancellationToken cancellationToken) =>
        (await database.PublicHolidays.Where(holiday => holiday.Date >= start && holiday.Date <= end)
            .Select(holiday => holiday.Date).ToListAsync(cancellationToken)).ToHashSet();

    public async Task<IReadOnlyDictionary<int, LeaveBalance>> GetBalancesAsync(Guid employeeId, int leaveTypeId,
        int startYear, int endYear, CancellationToken cancellationToken) =>
        await database.LeaveBalances
            .Where(balance => balance.EmployeeId == employeeId && balance.LeaveTypeId == leaveTypeId
                && balance.Year >= startYear && balance.Year <= endYear)
            .ToDictionaryAsync(balance => balance.Year, cancellationToken);

    public async Task<IReadOnlyDictionary<int, int>> GetPendingDaysAsync(Guid employeeId, int leaveTypeId,
        int startYear, int endYear, CancellationToken cancellationToken) =>
        await PendingApplications(employeeId).Where(application => application.LeaveTypeId == leaveTypeId)
            .SelectMany(application => application.Allocations)
            .Where(allocation => allocation.Year >= startYear && allocation.Year <= endYear)
            .GroupBy(allocation => allocation.Year)
            .Select(year => new { Year = year.Key, Days = year.Sum(allocation => allocation.Days) })
            .ToDictionaryAsync(year => year.Year, year => year.Days, cancellationToken);

    public Task<LeaveApplication?> FindApplicationAsync(Guid employeeId, Guid id, CancellationToken cancellationToken) =>
        database.LeaveApplications.Include(application => application.ApprovalTasks)
            .SingleOrDefaultAsync(application => application.EmployeeId == employeeId
            && application.Id == id, cancellationToken);

    public void AddBalance(LeaveBalance balance) => database.LeaveBalances.Add(balance);
    public void AddApplication(LeaveApplication application) => database.LeaveApplications.Add(application);

    public async Task<IReadOnlyList<LeaveTypeDto>> GetTypesAsync(CancellationToken cancellationToken) =>
        await database.LeaveTypes.Where(type => type.IsActive).OrderBy(type => type.Id)
            .Select(type => new LeaveTypeDto(type.Id, type.Code, type.Name, type.DefaultAnnualEntitlement, type.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LeaveBalanceDto>?> GetBalancesAsync(Guid userId, int year,
        CancellationToken cancellationToken)
    {
        var employeeId = await FindEmployeeIdAsync(userId, cancellationToken);
        if (employeeId is null)
        {
            return null;
        }

        var balances = database.LeaveBalances.Where(balance => balance.EmployeeId == employeeId && balance.Year == year);
        var pending = PendingApplications(employeeId.Value);
        return await (
            from type in database.LeaveTypes
            join balance in balances on type.Id equals balance.LeaveTypeId into balancesByType
            from balance in balancesByType.DefaultIfEmpty()
            where type.IsActive || balance != null
            orderby type.Id
            select new LeaveBalanceDto(type.Id, type.Name, year,
                balance == null ? type.DefaultAnnualEntitlement : balance.Entitlement,
                balance == null ? 0 : balance.UsedDays,
                pending.Where(application => application.LeaveTypeId == type.Id)
                    .SelectMany(application => application.Allocations)
                    .Where(allocation => allocation.Year == year).Sum(allocation => allocation.Days),
                type.IsActive)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LeaveSummaryDto>?> GetApplicationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var employeeId = await FindEmployeeIdAsync(userId, cancellationToken);
        if (employeeId is null)
        {
            return null;
        }

        return await database.LeaveApplications.Where(application => application.EmployeeId == employeeId)
            .OrderByDescending(application => application.SubmittedAt).ThenByDescending(application => application.Id)
            .Select(application => new LeaveSummaryDto(application.Id, application.Reference, application.LeaveType.Name,
                application.StartDate, application.EndDate, application.Days, application.Status, application.SubmittedAt))
            .ToListAsync(cancellationToken);
    }

    public Task<LeaveDetailsDto?> GetApplicationAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        database.LeaveApplications.Where(application => application.Id == id &&
            database.Employees.Any(employee => employee.UserId == userId && employee.Id == application.EmployeeId))
            .Select(application => new LeaveDetailsDto(application.Id, application.Reference, application.LeaveType.Name,
                application.StartDate, application.EndDate, application.Days, application.Reason, application.Status,
                application.SubmittedAt, application.CreatedAt, application.UpdatedAt,
                application.ApprovalTasks.OrderBy(task => task.Stage)
                    .Select(task => new ApprovalProgress(task.Stage, task.Status, task.CompletedAt, task.Note)).ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    private Task<Guid?> FindEmployeeIdAsync(Guid userId, CancellationToken cancellationToken) =>
        database.Employees.Where(employee => employee.UserId == userId).Select(employee => (Guid?)employee.Id)
            .SingleOrDefaultAsync(cancellationToken);

    private IQueryable<LeaveApplication> PendingApplications(Guid employeeId) =>
        database.LeaveApplications.Where(application => application.EmployeeId == employeeId
            && application.Status == LeaveStatus.PendingApproval);
}
