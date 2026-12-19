using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Infrastructure.Employees;
using EmployeeLeaveManagement.Infrastructure.Identity;
using EmployeeLeaveManagement.Infrastructure.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeLeaveManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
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
        services.AddScoped<IAccountSession, AccountSession>();
        services.AddScoped<DevelopmentSeeder>();
        services.AddScoped<SqlLeaveStore>();
        services.AddScoped<ILeaveStore>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<ILeaveQueries>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<IApprovalStore>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<IApprovalQueries>(provider => provider.GetRequiredService<SqlLeaveStore>());
        services.AddScoped<IApprovalRoutes>(provider => provider.GetRequiredService<SqlLeaveStore>());

        return services;
    }
}
