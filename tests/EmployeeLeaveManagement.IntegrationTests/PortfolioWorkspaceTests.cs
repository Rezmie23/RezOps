using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using EmployeeLeaveManagement.Web.Features.Leave;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EmployeeLeaveManagement.IntegrationTests;

public sealed class PortfolioWorkspaceTests(SqlServerWebFixture fixture) : IClassFixture<SqlServerWebFixture>
{
    [Fact]
    public async Task DemoSeedingPreservesOriginalAccountsAndRoutesOnlyToAssignedManagers()
    {
        await SeedDemoAsync();
        using var original = await SignInAsync("employee@flowerp.example", fixture.PasswordFor(Roles.Employee));
        Assert.Contains("DEV-001", await original.GetStringAsync("/workspace"));
        using var employee = await SignInDemoAsync("aina.rahman", "RPO-102");
        var workspace = await employee.GetStringAsync("/workspace");
        Assert.Contains("RezOps", workspace);
        Assert.Contains("Software Engineer", workspace);
        Assert.Contains("Lim Jia Wei", workspace);

        using var engineer = await SignInDemoAsync("jiawei.lim", "RPO-101");
        using var sales = await SignInDemoAsync("farah.ismail", "RPO-104");
        using var hr = await SignInDemoAsync("kavitha.nair", "RPO-107");
        var directory = await hr.GetStringAsync("/people?search=Account%20Executive");
        Assert.Contains("Daniel Tan Wei Ming", directory);
        Assert.Contains("daniel.tan@rezpeopleops.example", directory);
        Assert.DoesNotContain("Nur Aina", directory);
        var legacy = await hr.GetStringAsync("/people?search=manager%40flowerp.example");
        Assert.Contains("manager@flowerp.example", legacy);
        var routing = await hr.GetStringAsync("/approval-routes");
        Assert.Contains("manager@flowerp.example", routing);
        Assert.Contains("jiawei.lim@rezpeopleops.example", routing);

        var token = await employee.GetFromJsonAsync<LeaveFormToken>("/api/leave/antiforgery");
        employee.DefaultRequestHeaders.Add(token!.HeaderName, token.RequestToken);
        var types = (await employee.GetFromJsonAsync<LeaveTypeDto[]>("/api/leave/types"))!;
        var annual = types.Single(type => type.Code == "ANNUAL");
        var day = FirstMonday(2056);
        using var submitted = await employee.PostAsJsonAsync("/api/leave/applications",
            new { LeaveTypeId = annual.Id, StartDate = day, EndDate = day, Reason = "Demo route verification" });
        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);

        Assert.Contains("Nur Aina", await engineer.GetStringAsync("/approvals"));
        Assert.DoesNotContain("Nur Aina", await sales.GetStringAsync("/approvals"));
        Assert.DoesNotContain("Nur Aina", await hr.GetStringAsync("/approvals"));
        using var forbidden = await sales.GetAsync("/people");
        Assert.Equal("/account/denied", forbidden.Headers.Location!.AbsolutePath);

        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        Assert.Equal(16, await database.Employees.CountAsync());
        Assert.Equal(4, await database.ApprovalRoutes.CountAsync());

        var response = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        var requestId = response.GetProperty("id").GetGuid();
        var reference = response.GetProperty("reference").GetString()!;
        var steps = await database.ApprovalTasks.Where(task => task.ApplicationId == requestId)
            .ToDictionaryAsync(task => task.Stage, task => task.Id);
        var managerUrl = $"/approvals/{steps[ApprovalStage.Manager]}";
        using var managerApproval = await engineer.PostAsync($"{managerUrl}/decision",
            Form(await engineer.GetStringAsync(managerUrl), new("Decision", "approve"), new("Note", "Coverage arranged")));
        Assert.Equal(HttpStatusCode.Redirect, managerApproval.StatusCode);

        var hrUrl = $"/approvals/{steps[ApprovalStage.Hr]}";
        var hrReview = await hr.GetStringAsync(hrUrl);
        Assert.Contains("Coverage arranged", hrReview);
        using var hrApproval = await hr.PostAsync($"{hrUrl}/decision",
            Form(hrReview, new("Decision", "approve"), new("Note", "Approved by People Operations")));
        Assert.Equal(HttpStatusCode.Redirect, hrApproval.StatusCode);
        Assert.Contains("Approved by People Operations", await employee.GetStringAsync($"/leave/{requestId}"));
        var balance = (await employee.GetFromJsonAsync<LeaveBalanceDto[]>("/api/leave/balances?year=2056"))!
            .Single(entry => entry.LeaveTypeId == annual.Id);
        Assert.Equal(1, balance.UsedDays);
        Assert.Equal(0, balance.PendingDays);
        Assert.Contains(reference, await hr.GetStringAsync("/erp-exports"));
        Assert.Equal(1, await database.ErpOutboxMessages.CountAsync(message => message.ApplicationId == requestId));
    }

    [Fact]
    public async Task HrCanEditProfileAndSettingsWithoutReducingAnExistingReservation()
    {
        using var employee = await SignInAsync("employee@flowerp.example", fixture.PasswordFor(Roles.Employee));
        using var hr = await SignInAsync("hr@flowerp.example", fixture.PasswordFor(Roles.HrAdministrator));
        using var unauthorized = await employee.GetAsync("/leave-settings");
        Assert.Equal("/account/denied", unauthorized.Headers.Location!.AbsolutePath);
        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        var employeeId = await database.Employees.Where(entry => entry.Number == "DEV-001")
            .Select(entry => entry.Id).SingleAsync();
        var people = await hr.GetStringAsync($"/people/{employeeId}");
        using var changed = await hr.PostAsync($"/people/{employeeId}", Form(people,
            new("JobTitle", "QA Analyst"), new("WorkLocation", "Petaling Jaya")));
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Contains("QA Analyst", await employee.GetStringAsync("/workspace"));

        var form = await hr.GetStringAsync("/leave-settings?year=2057");
        var monday = FirstMonday(2057);
        using var holiday = await hr.PostAsync("/leave-settings/holidays", Form(form,
            new("date", monday.ToString("yyyy-MM-dd")), new("name", "Workflow verification holiday")));
        Assert.Equal(HttpStatusCode.Redirect, holiday.StatusCode);
        Assert.Contains("Workflow verification holiday", await hr.GetStringAsync("/leave-settings?year=2057"));

        var leaveToken = await employee.GetFromJsonAsync<LeaveFormToken>("/api/leave/antiforgery");
        employee.DefaultRequestHeaders.Add(leaveToken!.HeaderName, leaveToken.RequestToken);
        var types = (await employee.GetFromJsonAsync<LeaveTypeDto[]>("/api/leave/types"))!;
        var type = types.Single(entry => entry.Code == "ANNUAL");
        using var holidayLeave = await employee.PostAsJsonAsync("/api/leave/applications",
            new { LeaveTypeId = type.Id, StartDate = monday, EndDate = monday, Reason = "Holiday check" });
        Assert.Equal(HttpStatusCode.BadRequest, holidayLeave.StatusCode);
        var next = monday.AddDays(1);
        using var request = await employee.PostAsJsonAsync("/api/leave/applications",
            new { LeaveTypeId = type.Id, StartDate = next, EndDate = next, Reason = "Entitlement check" });
        Assert.Equal(HttpStatusCode.Created, request.StatusCode);

        using var overdraw = await hr.PostAsync("/leave-settings/entitlements", Form(form,
            new("employeeId", employeeId.ToString()), new("typeId", type.Id.ToString()),
            new("year", "2057"), new("days", "0")));
        Assert.Equal(HttpStatusCode.Redirect, overdraw.StatusCode);
        Assert.Contains("The entitlement must cover used and pending days.", await hr.GetStringAsync(overdraw.Headers.Location!));
        Assert.Equal(type.DefaultAnnualEntitlement, await database.LeaveBalances.Where(balance =>
            balance.EmployeeId == employeeId && balance.LeaveTypeId == type.Id && balance.Year == 2057)
            .Select(balance => balance.Entitlement).SingleAsync());
        using var valid = await hr.PostAsync("/leave-settings/entitlements", Form(form,
            new("employeeId", employeeId.ToString()), new("typeId", type.Id.ToString()),
            new("year", "2057"), new("days", "5")));
        Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
        var balances = (await employee.GetFromJsonAsync<LeaveBalanceDto[]>("/api/leave/balances?year=2057"))!;
        Assert.Equal(4, balances.Single(balance => balance.LeaveTypeId == type.Id).AvailableDays);
    }

    private async Task SeedDemoAsync()
    {
        using var seeded = fixture.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(Enumerable.Range(101, 13).Select(number =>
                KeyValuePair.Create<string, string?>($"PortfolioDemo:Passwords:RPO-{number}", DemoPassword($"RPO-{number}"))))));
        await using var scope = seeded.Services.CreateAsyncScope();
        var seeder = scope.ServiceProvider.GetRequiredService<PortfolioDemoSeeder>();
        await seeder.SeedAsync();
        await seeder.SeedAsync();
    }

    private string DemoPassword(string number) => fixture.PasswordFor(Roles.Employee) + number;

    private Task<HttpClient> SignInDemoAsync(string alias, string number) =>
        SignInAsync($"{alias}@rezpeopleops.example", DemoPassword(number));

    private async Task<HttpClient> SignInAsync(string email, string password)
    {
        var client = fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/account/login");
        using var response = await client.PostAsync("/account/login", Form(page, new("Email", email), new("Password", password)));
        Assert.Equal("/workspace", response.Headers.Location!.OriginalString);
        return client;
    }

    private static DateOnly FirstMonday(int year)
    {
        var start = new DateOnly(year, 1, 1);
        return start.AddDays(((int)DayOfWeek.Monday - (int)start.DayOfWeek + 7) % 7);
    }

    private static FormUrlEncodedContent Form(string page, params KeyValuePair<string, string>[] fields)
    {
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        return new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", token.Groups[1].Value)]);
    }
}
