using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Employees;

internal sealed class GetMyProfileHandler(FlowDbContext database) : IGetMyProfileHandler
{
    public Task<EmployeeProfile?> HandleAsync(GetMyProfile query, CancellationToken cancellationToken) =>
        database.Employees.AsNoTracking()
            .Where(employee => employee.UserId == query.UserId)
            .Select(employee => new EmployeeProfile(employee.Number, employee.FullName, employee.Department.Name))
            .SingleOrDefaultAsync(cancellationToken);
}
