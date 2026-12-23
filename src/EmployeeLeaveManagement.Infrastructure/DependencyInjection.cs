using System.Net.Mail;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Infrastructure.Employees;
using EmployeeLeaveManagement.Infrastructure.Identity;
using EmployeeLeaveManagement.Infrastructure.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeLeaveManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString,
        IConfiguration configuration)
    {
        services.AddDbContext<FlowDbContext>(options => options.UseSqlServer(connectionString));

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
        })
            .AddEntityFrameworkStores<FlowDbContext>();

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/account/login";
            options.AccessDeniedPath = "/account/denied";
        });
        services.AddScoped<IGetMyProfileHandler, GetMyProfileHandler>();
        services.AddScoped<IWorkspaceQueries, SqlWorkspaceQueries>();
        services.AddScoped<IPeopleDirectory, SqlPeopleDirectory>();
        services.AddScoped<IAccountSession, AccountSession>();
        services.AddScoped<DevelopmentSeeder>();
        services.AddScoped<PortfolioDemoSeeder>();
        services.AddScoped<SqlLeaveStore>();
        services.AddScoped<ILeaveStore>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<ILeaveQueries>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<IApprovalStore>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<IApprovalQueries>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<IApprovalRoutes>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<ILeaveAdministration>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<SqlLeaveActivity>();
        services.AddScoped<ILeaveActivityStore>(provider => provider.GetRequiredService<SqlLeaveActivity>());
        services.AddScoped<ILeaveActivityQueries>(provider => provider.GetRequiredService<SqlLeaveActivity>());
        services.AddOptions<LeaveMailOptions>().Bind(configuration.GetSection("LeaveMail"))
            .Validate(options => !options.Enabled || (!string.IsNullOrWhiteSpace(options.Host)
                && options.Port is > 0 and <= 65535 && MailAddress.TryCreate(options.From, out _)
                && string.IsNullOrEmpty(options.UserName) == string.IsNullOrEmpty(options.Password)
                && (options.UseTls || string.IsNullOrEmpty(options.UserName))),
                "Configure the SMTP host, port and sender. SMTP credentials require TLS.")
            .ValidateOnStart();
        services.AddHostedService<LeaveMailWorker>();
        services.AddScoped<IErpExports, SqlErpExports>();
        services.AddSingleton<IErpGateway, MockErpGateway>();
        services.AddOptions<ErpWorkerOptions>().Bind(configuration.GetSection("ErpExport"))
            .Validate(options => options.SimulateFailures is >= 0 and <= 5, "ERP simulated failures must be between 0 and 5.")
            .ValidateOnStart();
        services.AddHostedService<ErpOutboxWorker>();

        return services;
    }
}
