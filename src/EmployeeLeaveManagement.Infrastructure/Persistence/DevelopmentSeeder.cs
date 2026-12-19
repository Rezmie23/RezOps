using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EmployeeLeaveManagement.Infrastructure.Persistence;

public sealed class DevelopmentSeeder(
    FlowDbContext database,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles,
    IConfiguration configuration)
{
    private static readonly SeedAccount[] Accounts =
    [
        new(Roles.Employee, "employee@flowerp.example", "DEV-001", "Design Employee"),
        new(Roles.Manager, "manager@flowerp.example", "DEV-002", "Development Manager"),
        new(Roles.HrAdministrator, "hr@flowerp.example", "DEV-003", "HR Administrator")
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var department = await database.Departments.SingleOrDefaultAsync(
            department => department.Code == "DEV", cancellationToken);
        if (department is null)
        {
            department = new Department("DEV", "Development");
            database.Departments.Add(department);
        }

        var employees = new Dictionary<string, Guid>();
        foreach (var account in Accounts)
        {
            if (!await roles.RoleExistsAsync(account.Role))
            {
                EnsureSucceeded(await roles.CreateAsync(new IdentityRole<Guid>(account.Role)), account.Role);
            }

            var user = await users.FindByNameAsync(account.Email);
            if (user is null)
            {
                var key = $"DevelopmentSeed:Passwords:{account.Role}";
                var password = configuration[key];
                if (string.IsNullOrWhiteSpace(password))
                {
                    throw new InvalidOperationException($"Set the configuration key '{key}' to create {account.Email}.");
                }

                user = new ApplicationUser { UserName = account.Email, Email = account.Email, EmailConfirmed = true };
                EnsureSucceeded(await users.CreateAsync(user, password), account.Email);
            }

            if (!await users.IsInRoleAsync(user, account.Role))
            {
                EnsureSucceeded(await users.AddToRoleAsync(user, account.Role), account.Email);
            }

            var employee = await database.Employees.SingleOrDefaultAsync(entry => entry.UserId == user.Id, cancellationToken);
            if (employee is null)
            {
                employee = new Employee(user.Id, account.Number, account.FullName, department.Id);
                database.Employees.Add(employee);
            }

            employees.Add(account.Role, employee.Id);
        }

        if (!await database.ApprovalRoutes.AnyAsync(route => route.DepartmentId == department.Id, cancellationToken))
        {
            database.ApprovalRoutes.Add(new ApprovalRoute(department.Id, employees[Roles.Manager],
                employees[Roles.HrAdministrator]));
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureSucceeded(IdentityResult result, string subject)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Development seed failed for {subject}: {errors}.");
        }
    }

    private sealed record SeedAccount(string Role, string Email, string Number, string FullName);
}
