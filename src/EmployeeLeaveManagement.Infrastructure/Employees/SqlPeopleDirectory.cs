using System.Linq.Expressions;
using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Employees;

internal sealed class SqlPeopleDirectory(FlowDbContext database) : IPeopleDirectory
{
    private static readonly Expression<Func<Employee, StaffMember>> Project = employee =>
        new StaffMember(employee.Id, employee.Number, employee.FullName, employee.Department.Name, employee.JobTitle,
            employee.WorkLocation, employee.ReportsTo == null ? null : employee.ReportsTo.FullName);

    public async Task<PeopleDirectory> GetAsync(Guid? departmentId, string? search, CancellationToken cancellationToken)
    {
        search = search?.Trim();
        var employees = database.Employees.AsNoTracking()
            .Where(employee => departmentId == null || employee.DepartmentId == departmentId);
        if (!string.IsNullOrEmpty(search))
        {
            employees = employees.Where(employee => employee.FullName.Contains(search)
                || employee.Number.Contains(search) || (employee.JobTitle != null && employee.JobTitle.Contains(search)));
        }

        var departments = await database.Departments.OrderBy(entry => entry.Name)
            .Select(entry => new DepartmentOption(entry.Id, entry.Code, entry.Name)).ToListAsync(cancellationToken);
        var staff = await employees.OrderBy(entry => entry.FullName).ThenBy(entry => entry.Number).Take(100)
            .Select(Project).ToListAsync(cancellationToken);
        return new PeopleDirectory(departments, staff, departmentId, search);
    }

    public Task<StaffMember?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        database.Employees.Where(employee => employee.Id == id).Select(Project).SingleOrDefaultAsync(cancellationToken);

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
