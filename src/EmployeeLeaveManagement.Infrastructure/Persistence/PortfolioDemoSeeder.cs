using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EmployeeLeaveManagement.Infrastructure.Persistence;

public sealed class PortfolioDemoSeeder(FlowDbContext database, UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles, IConfiguration configuration)
{
    private static readonly DemoDepartment[] Departments =
    [
        new("RPO-ENG", "Engineering", "Bangsar South, Kuala Lumpur", "RPO-101"),
        new("RPO-SALES", "Sales", "George Town, Penang", "RPO-104"),
        new("RPO-PEOPLE", "People Operations", "Bangsar South, Kuala Lumpur", "RPO-106")
    ];

    private static readonly DemoPerson[] People =
    [
        new("RPO-101", "Lim Jia Wei", "jiawei.lim", "Engineering Manager", "RPO-ENG", Roles.Manager),
        new("RPO-102", "Nur Aina binti Rahman", "aina.rahman", "Software Engineer", "RPO-ENG", Roles.Employee, "RPO-101"),
        new("RPO-103", "Ravi a/l Subramaniam", "ravi.subramaniam", "Site Reliability Engineer", "RPO-ENG", Roles.Employee, "RPO-101"),
        new("RPO-104", "Siti Farah binti Ismail", "farah.ismail", "Regional Sales Manager", "RPO-SALES", Roles.Manager),
        new("RPO-105", "Daniel Tan Wei Ming", "daniel.tan", "Account Executive", "RPO-SALES", Roles.Employee, "RPO-104"),
        new("RPO-106", "Muhammad Harith bin Omar", "harith.omar", "People Operations Manager", "RPO-PEOPLE", Roles.Manager),
        new("RPO-107", "Kavitha Nair", "kavitha.nair", "HR Business Partner", "RPO-PEOPLE", Roles.HrAdministrator, "RPO-106"),
        new("RPO-108", "Alyssa anak Janting", "alyssa.janting", "People Operations Coordinator", "RPO-PEOPLE", Roles.Employee, "RPO-106"),
        new("RPO-109", "Wong Mei Lin", "meilin.wong", "Quality Assurance Engineer", "RPO-ENG", Roles.Employee, "RPO-101"),
        new("RPO-110", "Muhammad Izzat bin Azman", "izzat.azman", "Cloud Platform Engineer", "RPO-ENG", Roles.Employee, "RPO-101"),
        new("RPO-111", "Nithya a/p Krishnan", "nithya.krishnan", "Customer Success Specialist", "RPO-SALES", Roles.Employee, "RPO-104"),
        new("RPO-112", "Ahmad Hakim bin Yusof", "hakim.yusof", "Sales Operations Analyst", "RPO-SALES", Roles.Employee, "RPO-104"),
        new("RPO-113", "Dayang Izzati binti Awang", "izzati.awang", "Payroll Analyst", "RPO-PEOPLE", Roles.Employee, "RPO-106")
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        foreach (var role in People.Select(person => person.Role).Distinct())
        {
            if (!await roles.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roles.CreateAsync(new IdentityRole<Guid>(role)), role);
            }
        }

        var departments = new Dictionary<string, Department>();
        foreach (var definition in Departments)
        {
            var department = await database.Departments.SingleOrDefaultAsync(entry => entry.Code == definition.Code, cancellationToken);
            if (department is null)
            {
                department = new Department(definition.Code, definition.Name);
                database.Departments.Add(department);
            }

            departments.Add(definition.Code, department);
        }

        var employees = new Dictionary<string, Employee>();
        var created = new List<(Employee Employee, string Supervisor)>();
        foreach (var person in People)
        {
            var email = $"{person.Alias}@rezpeopleops.example";
            var key = $"PortfolioDemo:Passwords:{person.Number}";
            var password = configuration[key];
            var user = await users.FindByNameAsync(email);
            if (user is null)
            {
                if (string.IsNullOrWhiteSpace(password))
                {
                    throw new InvalidOperationException($"Configure '{key}' before creating the demo account.");
                }

                user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
                EnsureSucceeded(await users.CreateAsync(user, password), person.Number);
            }
            else if (!string.IsNullOrWhiteSpace(password) && (user.PasswordHash is null
                || users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed))
            {
                throw new InvalidOperationException($"The supplied demo password does not match the existing {person.Number} account.");
            }

            if (!await users.IsInRoleAsync(user, person.Role))
            {
                EnsureSucceeded(await users.AddToRoleAsync(user, person.Role), person.Number);
            }

            var profile = await database.Employees.SingleOrDefaultAsync(entry => entry.UserId == user.Id, cancellationToken);
            if (profile is null)
            {
                profile = new Employee(user.Id, person.Number, person.Name, departments[person.Department].Id);
                profile.SetWorkDetails(person.Title, Departments.Single(entry => entry.Code == person.Department).Location);
                database.Employees.Add(profile);
                if (person.Supervisor is string supervisor)
                {
                    created.Add((profile, supervisor));
                }
            }
            else if (profile.Number != person.Number)
            {
                throw new InvalidOperationException($"The demo sign-in is linked to an unexpected employee number for {person.Number}.");
            }

            employees.Add(person.Number, profile);
        }

        foreach (var (employee, supervisor) in created)
        {
            employee.AssignSupervisor(employees[supervisor].Id);
        }

        var hr = employees["RPO-107"];
        foreach (var definition in Departments)
        {
            var departmentId = departments[definition.Code].Id;
            if (!await database.ApprovalRoutes.AnyAsync(route => route.DepartmentId == departmentId, cancellationToken))
            {
                database.ApprovalRoutes.Add(new ApprovalRoute(departmentId, employees[definition.Manager].Id, hr.Id));
            }
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureSucceeded(IdentityResult result, string subject)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Demo account setup failed for {subject} ({string.Join(", ", result.Errors.Select(error => error.Code))}).");
        }
    }

    private sealed record DemoDepartment(string Code, string Name, string Location, string Manager);
    private sealed record DemoPerson(string Number, string Name, string Alias, string Title, string Department,
        string Role, string? Supervisor = null);
}
