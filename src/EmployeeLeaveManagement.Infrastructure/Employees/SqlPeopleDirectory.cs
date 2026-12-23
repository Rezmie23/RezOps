using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Employees;

internal sealed class SqlPeopleDirectory(FlowDbContext database) : IPeopleDirectory
{
    public async Task<PeopleDirectory> GetAsync(Guid? departmentId, string? search, CancellationToken cancellationToken)
    {
        search = search?.Trim();
        var employees = database.Employees.AsNoTracking()
            .Where(employee => departmentId == null || employee.DepartmentId == departmentId);
        if (!string.IsNullOrEmpty(search))
        {
            employees = employees.Where(employee => employee.FullName.Contains(search)
                || employee.Number.Contains(search) || (employee.JobTitle != null && employee.JobTitle.Contains(search))
                || database.Users.Any(user => user.Id == employee.UserId && user.UserName != null && user.UserName.Contains(search)));
        }

        var departments = await database.Departments.OrderBy(entry => entry.Name)
            .Select(entry => new DepartmentOption(entry.Id, entry.Code, entry.Name)).ToListAsync(cancellationToken);
        var staff = await Project(employees).Take(100).ToListAsync(cancellationToken);
        return new PeopleDirectory(departments, staff, departmentId, search);
    }

    public Task<StaffMember?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Project(database.Employees.Where(employee => employee.Id == id)).SingleOrDefaultAsync(cancellationToken);

    private IQueryable<StaffMember> Project(IQueryable<Employee> employees) =>
        from employee in employees
        join user in database.Users on employee.UserId equals user.Id
        orderby employee.FullName, employee.Number
        select new StaffMember(employee.Id, employee.Number, employee.FullName, employee.Department.Name,
            employee.JobTitle, employee.WorkLocation, employee.ReportsTo == null ? null : employee.ReportsTo.FullName,
            user.UserName);

    public async Task<bool> UpdateWorkDetailsAsync(Guid id, string? jobTitle, string? workLocation,
        CancellationToken cancellationToken)
    {
        var employee = await database.Employees.FindAsync([id], cancellationToken);
        if (employee is null)
        {
            return false;
        }

        employee.SetWorkDetails(jobTitle, workLocation);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }
}
