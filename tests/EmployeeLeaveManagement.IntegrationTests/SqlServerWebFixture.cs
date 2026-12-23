using System.Security.Cryptography;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Infrastructure.Identity;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace EmployeeLeaveManagement.IntegrationTests;

public sealed class SqlServerWebFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string connection = new SqlConnectionStringBuilder
    {
        DataSource = Environment.GetEnvironmentVariable("LEAVE_TEST_SQL_SERVER") ?? @"(localdb)\MSSQLLocalDB",
        InitialCatalog = $"EmployeeLeaveManagement_Test_{Guid.NewGuid():N}",
        IntegratedSecurity = true,
        Encrypt = true,
        TrustServerCertificate = true
    }.ConnectionString;

    private readonly Dictionary<string, string> passwords = new()
    {
        [Roles.Employee] = NewPassword(),
        [Roles.Manager] = NewPassword(),
        [Roles.HrAdministrator] = NewPassword()
    };

    public string UnassignedPassword { get; } = NewPassword();

    public string PasswordFor(string role) => passwords[role];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            passwords.Select(entry => KeyValuePair.Create<string, string?>(
                $"DevelopmentSeed:Passwords:{entry.Key}", entry.Value))
                .Append(KeyValuePair.Create<string, string?>("ErpExport:Enabled", "false"))));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<FlowDbContext>>();
            services.RemoveAll<DbContextOptions<FlowDbContext>>();
            services.RemoveAll<FlowDbContext>();
            services.AddDbContext<FlowDbContext>(options => options.UseSqlServer(connection));
        });
    }

    public async Task InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        await database.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>();
        await seeder.SeedAsync();
        await seeder.SeedAsync();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var result = await users.CreateAsync(new ApplicationUser
        {
            UserName = "unassigned@flowerp.example",
            Email = "unassigned@flowerp.example"
        }, UnassignedPassword);
        Assert.True(result.Succeeded);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FlowDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }

    private static string NewPassword() => "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
}
