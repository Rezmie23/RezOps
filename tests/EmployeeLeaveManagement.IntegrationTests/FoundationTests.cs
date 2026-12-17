using System.Net;
using System.Text.RegularExpressions;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EmployeeLeaveManagement.IntegrationTests;

public sealed class FoundationTests(SqlServerWebFixture fixture) : IClassFixture<SqlServerWebFixture>
{
    [Fact]
    public async Task MigrationAndRepeatedSeedingCreateOneDepartmentAndThreeLinkedEmployeeProfiles()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();

        Assert.Contains("20261217100527_InitialFoundation", await database.Database.GetAppliedMigrationsAsync());
        Assert.False(database.Database.HasPendingModelChanges());
        Assert.Equal("DEV", (await database.Departments.SingleAsync()).Code);
        Assert.Equal(3, await database.Employees.CountAsync());
        Assert.Equal(3, await database.UserRoles.CountAsync());
    }

    [Theory]
    [InlineData("employee", Roles.Employee, "DEV-001", "Employee")]
    [InlineData("manager", Roles.Manager, "DEV-002", "Manager")]
    [InlineData("hr", Roles.HrAdministrator, "DEV-003", "HR Administrator")]
    public async Task SeededAccountCanSignInReadOwnProfileAndSignOut(
        string account, string role, string employeeNumber, string roleLabel)
    {
        using var client = CreateClient();
        using var anonymous = await client.GetAsync("/workspace");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.StartsWith("/account/login", anonymous.Headers.Location!.AbsolutePath);

        using var signedIn = await SignInAsync(client, account, fixture.PasswordFor(role),
            "https://redirect.example/");
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal("/workspace", signedIn.Headers.Location!.OriginalString);

        var profile = await client.GetStringAsync("/workspace");
        Assert.Contains(employeeNumber, profile);
        Assert.Contains($">{roleLabel}</span>", profile);
        Assert.Contains("Development", profile);

        using var logout = await client.PostAsync("/account/logout", Form(profile));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        using var afterLogout = await client.GetAsync("/workspace");
        Assert.Equal(HttpStatusCode.Redirect, afterLogout.StatusCode);
        Assert.StartsWith("/account/login", afterLogout.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task SignedInAccountWithoutWorkforceRoleIsDenied()
    {
        using var client = CreateClient();
        using var signedIn = await SignInAsync(client, "unassigned", fixture.UnassignedPassword);
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);

        using var denied = await client.GetAsync("/workspace");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Equal("/account/denied", denied.Headers.Location!.AbsolutePath);
        using var deniedPage = await client.GetAsync(denied.Headers.Location.PathAndQuery);
        Assert.Equal(HttpStatusCode.Forbidden, deniedPage.StatusCode);
    }

    [Fact]
    public async Task LoginWithoutAntiforgeryTokenIsRejected()
    {
        using var client = CreateClient();
        using var result = await client.PostAsync("/account/login", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
    }

    private HttpClient CreateClient() =>
        fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string account, string password,
        string returnUrl = "")
    {
        var login = await client.GetStringAsync("/account/login");
        return await client.PostAsync("/account/login", Form(login,
            new("Email", $"{account}@flowerp.example"), new("Password", password), new("ReturnUrl", returnUrl)));
    }

    private static FormUrlEncodedContent Form(string page, params KeyValuePair<string, string>[] fields)
    {
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        return new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", token.Groups[1].Value)]);
    }
}
