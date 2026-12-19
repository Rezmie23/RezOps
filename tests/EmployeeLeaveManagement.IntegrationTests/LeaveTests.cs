using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Identity;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using EmployeeLeaveManagement.Web.Features.Leave;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EmployeeLeaveManagement.IntegrationTests;

public sealed class LeaveTests(SqlServerWebFixture fixture) : IClassFixture<SqlServerWebFixture>
{
    private const string EmployeeEmail = "employee@flowerp.example";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter<LeaveStatus>(),
            new JsonStringEnumConverter<ApprovalStage>(),
            new JsonStringEnumConverter<ApprovalTaskStatus>()
        }
    };

    [Fact]
    public async Task SubmittingPersistsAllocationsAndReservesOnlyWorkingDaysInEachYear()
    {
        var holiday = new DateOnly(2027, 1, 1);
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
            database.PublicHolidays.Add(new PublicHoliday(holiday, "Test public holiday"));
            await database.SaveChangesAsync();
        }

        using var client = await EmployeeClientAsync();
        var types = await client.GetFromJsonAsync<LeaveTypeDto[]>("/api/leave/types");
        Assert.NotNull(types);
        Assert.Equal(new[] { "Annual Leave", "Medical Leave", "Emergency Leave", "Unpaid Leave" },
            types.Select(type => type.Name));
        var typeId = types.Single(type => type.Code == "ANNUAL").Id;
        using var response = await SubmitAsync(client, typeId, new(2026, 12, 31), new(2027, 1, 4));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<LeaveDetailsDto>(JsonOptions))!;
        Assert.Equal(2, created.Days);
        Assert.StartsWith("LV-", created.Reference);
        Assert.Equal(LeaveStatus.PendingApproval, created.Status);
        Assert.Equal(created.CreatedAt, created.SubmittedAt);
        var details = await client.GetFromJsonAsync<LeaveDetailsDto>(response.Headers.Location!, JsonOptions);
        Assert.NotNull(details);
        Assert.Equal(created with { ApprovalProgress = details.ApprovalProgress }, details);
        Assert.Equal(created.ApprovalProgress, details.ApprovalProgress);

        var list = await client.GetFromJsonAsync<LeaveSummaryDto[]>("/api/leave/applications", JsonOptions);
        Assert.Contains(list!, entry => entry.Id == created.Id);
        Assert.Equal(1, (await BalanceAsync(client, typeId, 2026)).PendingDays);
        var balance = await BalanceAsync(client, typeId, 2027);
        Assert.Equal(1, balance.PendingDays);
        Assert.Equal(0, balance.UsedDays);
        Assert.Equal(balance.Entitlement, balance.RemainingDays);
        Assert.Equal(balance.Entitlement - 1, balance.AvailableDays);

        await using var readScope = fixture.Services.CreateAsyncScope();
        var persisted = await readScope.ServiceProvider.GetRequiredService<FlowDbContext>().LeaveApplications
            .AsNoTracking().Include(application => application.Allocations)
            .SingleAsync(application => application.Id == created.Id);
        Assert.Equal("Integration leave request", persisted.Reason);
        Assert.Equal(new[] { (2026, 1), (2027, 1) },
            persisted.Allocations.OrderBy(allocation => allocation.Year).Select(allocation => (allocation.Year, allocation.Days)));
    }

    [Fact]
    public async Task RejectsInvalidDateRangesMalformedDatesAndRangesWithNoWorkingDays()
    {
        using var client = await EmployeeClientAsync();
        var typeId = await TypeIdAsync(client, "ANNUAL");
        using var backwards = await SubmitAsync(client, typeId, new(2028, 1, 4), new(2028, 1, 3));
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
        using var weekend = await SubmitAsync(client, typeId, new(2028, 1, 1), new(2028, 1, 2));
        Assert.Equal(HttpStatusCode.BadRequest, weekend.StatusCode);
        using var malformed = await client.PostAsJsonAsync("/api/leave/applications",
            new { leaveTypeId = typeId, startDate = "2028-02-30", endDate = "2028-03-01", reason = "Invalid date test" });
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
    }

    [Fact]
    public async Task PendingRequestsBlockOverlapsAndOverAllowanceUntilCancelled()
    {
        using var client = await EmployeeClientAsync();
        var emergencyId = await TypeIdAsync(client, "EMERGENCY");
        var medicalId = await TypeIdAsync(client, "MEDICAL");
        var monday = FirstMonday(2030);
        using var original = await SubmitAsync(client, emergencyId, monday, monday.AddDays(3));
        Assert.Equal(HttpStatusCode.Created, original.StatusCode);
        var saved = (await original.Content.ReadFromJsonAsync<LeaveDetailsDto>(JsonOptions))!;

        using var overlap = await SubmitAsync(client, medicalId, monday.AddDays(3), monday.AddDays(3));
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Contains("overlap", await overlap.Content.ReadAsStringAsync());

        var nextMonday = monday.AddDays(7);
        using var excessive = await SubmitAsync(client, emergencyId, nextMonday, nextMonday.AddDays(1));
        Assert.Equal(HttpStatusCode.Conflict, excessive.StatusCode);
        Assert.Contains("available balance of 1", await excessive.Content.ReadAsStringAsync());

        using var cancelled = await client.PostAsync($"/api/leave/applications/{saved.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        var details = await client.GetFromJsonAsync<LeaveDetailsDto>($"/api/leave/applications/{saved.Id}", JsonOptions);
        Assert.Equal(LeaveStatus.Cancelled, details!.Status);
        Assert.True(details.UpdatedAt >= details.SubmittedAt);
        var balance = await BalanceAsync(client, emergencyId, 2030);
        Assert.Equal(0, balance.PendingDays);
        Assert.Equal(0, balance.UsedDays);
        Assert.Equal(balance.Entitlement, balance.AvailableDays);

        using var repeat = await client.PostAsync($"/api/leave/applications/{saved.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        using var replacement = await SubmitAsync(client, emergencyId, monday, monday.AddDays(4));
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
    }

    [Fact]
    public async Task ConcurrentNonOverlappingRequestsCannotOverspendTheSameAllowance()
    {
        using var first = await EmployeeClientAsync();
        using var second = await EmployeeClientAsync();
        var typeId = await TypeIdAsync(first, "EMERGENCY");
        var monday = FirstMonday(2031);
        var results = await Task.WhenAll(SubmitAsync(first, typeId, monday, monday.AddDays(2)),
            SubmitAsync(second, typeId, monday.AddDays(7), monday.AddDays(9)));

        using var firstResult = results[0];
        using var secondResult = results[1];
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(3, (await BalanceAsync(first, typeId, 2031)).PendingDays);
    }

    [Fact]
    public async Task OtherEmployeesCannotReadOrCancelAnApplication()
    {
        using var owner = await EmployeeClientAsync();
        var typeId = await TypeIdAsync(owner, "ANNUAL");
        var date = FirstMonday(2032);
        using var created = await SubmitAsync(owner, typeId, date, date);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = (await created.Content.ReadFromJsonAsync<LeaveDetailsDto>(JsonOptions))!;

        var password = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        const string otherEmail = "another-employee@example.test";
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = otherEmail, Email = otherEmail };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, Roles.Employee)).Succeeded);
            var departmentId = await database.Departments.Select(department => department.Id).SingleAsync();
            database.Employees.Add(new Employee(user.Id, "TEST-SECOND", "Another Employee", departmentId));
            await database.SaveChangesAsync();
        }

        using var other = await SignInAsync(otherEmail, password);
        await SetAntiforgeryAsync(other);
        using var details = await other.GetAsync($"/api/leave/applications/{saved.Id}");
        using var cancel = await other.PostAsync($"/api/leave/applications/{saved.Id}/cancel", null);
        using var page = await other.GetAsync($"/leave/{saved.Id}");
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<LeaveSummaryDto[]>("/api/leave/applications", JsonOptions))!);
        Assert.Equal(0, (await BalanceAsync(other, typeId, 2032)).PendingDays);
        Assert.Equal(1, (await BalanceAsync(owner, typeId, 2032)).PendingDays);
    }

    [Theory]
    [InlineData("manager@flowerp.example", Roles.Manager)]
    [InlineData("hr@flowerp.example", Roles.HrAdministrator)]
    public async Task OtherRolesCannotAccessEmployeeLeave(string email, string role)
    {
        using var client = await SignInAsync(email, fixture.PasswordFor(role));
        using var response = await client.GetAsync("/api/leave/applications");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ApiRequiresIdentityAndAntiforgeryToken()
    {
        using var anonymous = CreateClient();
        using var response = await anonymous.GetAsync("/api/leave/types");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        using var employee = await SignInAsync(EmployeeEmail, fixture.PasswordFor(Roles.Employee));
        using var noToken = await SubmitAsync(employee, 1, FirstMonday(2033), FirstMonday(2033));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
    }

    [Fact]
    public async Task InactiveTypeIsUnavailableAndEmployeeEntitlementOverridesTheDefault()
    {
        using var client = await EmployeeClientAsync();
        var unpaid = await TypeIdAsync(client, "UNPAID");
        var annual = await TypeIdAsync(client, "ANNUAL");
        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        var employeeId = await database.Employees.Where(employee => employee.Number == "DEV-001")
            .Select(employee => employee.Id).SingleAsync();
        database.LeaveBalances.Add(new LeaveBalance(employeeId, annual, 2034, 1));
        await database.SaveChangesAsync();
        await database.Database.ExecuteSqlInterpolatedAsync($"UPDATE LeaveTypes SET IsActive = 0 WHERE Id = {unpaid}");

        try
        {
            var activeTypes = await client.GetFromJsonAsync<LeaveTypeDto[]>("/api/leave/types");
            Assert.DoesNotContain(activeTypes!, type => type.Id == unpaid);
            var monday = FirstMonday(2034);
            using var inactive = await SubmitAsync(client, unpaid, monday, monday);
            Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
            using var excessive = await SubmitAsync(client, annual, monday, monday.AddDays(1));
            Assert.Equal(HttpStatusCode.Conflict, excessive.StatusCode);
            Assert.Equal(1, (await BalanceAsync(client, annual, 2034)).Entitlement);
        }
        finally
        {
            await database.Database.ExecuteSqlInterpolatedAsync($"UPDATE LeaveTypes SET IsActive = 1 WHERE Id = {unpaid}");
        }
    }

    private async Task<HttpClient> EmployeeClientAsync()
    {
        var client = await SignInAsync(EmployeeEmail, fixture.PasswordFor(Roles.Employee));
        await SetAntiforgeryAsync(client);
        return client;
    }

    private HttpClient CreateClient() =>
        fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> SignInAsync(string email, string password)
    {
        var client = CreateClient();
        var form = await client.GetStringAsync("/account/login");
        var token = Regex.Match(form, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        using var response = await client.PostAsync("/account/login", new FormUrlEncodedContent([
            new("Email", email), new("Password", password), new("__RequestVerificationToken", token.Groups[1].Value)]));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private static async Task SetAntiforgeryAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<LeaveFormToken>("/api/leave/antiforgery");
        client.DefaultRequestHeaders.Add(token!.HeaderName, token.RequestToken);
    }

    private static async Task<int> TypeIdAsync(HttpClient client, string code) =>
        (await client.GetFromJsonAsync<LeaveTypeDto[]>("/api/leave/types"))!.Single(type => type.Code == code).Id;

    private static async Task<LeaveBalanceDto> BalanceAsync(HttpClient client, int typeId, int year) =>
        (await client.GetFromJsonAsync<LeaveBalanceDto[]>($"/api/leave/balances?year={year}"))!
            .Single(balance => balance.LeaveTypeId == typeId);

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, int typeId, DateOnly start, DateOnly end) =>
        client.PostAsJsonAsync("/api/leave/applications",
            new LeaveInput { LeaveTypeId = typeId, StartDate = start, EndDate = end, Reason = "Integration leave request" });

    private static DateOnly FirstMonday(int year)
    {
        var date = new DateOnly(year, 1, 1);
        return date.AddDays(((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7);
    }
}
