using System.Text.Json.Serialization;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;

const string seedCommand = "--seed-development";
const string demoCommand = "--seed-portfolio-demo";
var seedDevelopment = args.Contains(seedCommand, StringComparer.Ordinal);
var seedDemo = args.Contains(demoCommand, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != seedCommand && argument != demoCommand).ToArray());

if ((seedDevelopment || seedDemo) && !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("Development accounts can only be seeded in the Development environment.");
}

builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<LeaveStatus>());
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<ApprovalStage>());
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<ApprovalTaskStatus>());
    });
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<SubmitLeaveHandler>();
builder.Services.AddScoped<CancelLeaveHandler>();
builder.Services.AddScoped<DecideApprovalHandler>();
builder.Services.AddScoped<ConfigureApprovalRouteHandler>();
builder.Services.AddScoped<RecordLeaveActivity>();
builder.Services.AddOpenApi("v1", options =>
    options.ShouldInclude = description => description.RelativePath?.StartsWith("api/leave/", StringComparison.Ordinal) == true);
builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("FlowERP")
    ?? throw new InvalidOperationException("Configure the ConnectionStrings:FlowERP setting."), builder.Configuration);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Workforce", policy => policy.RequireRole(Roles.Employee, Roles.Manager, Roles.HrAdministrator));

var app = builder.Build();

if (seedDevelopment || seedDemo)
{
    await using var scope = app.Services.CreateAsyncScope();
    if (seedDevelopment)
    {
        await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync();
        Console.WriteLine("Development accounts and employee profiles are ready.");
    }

    if (seedDemo)
    {
        await scope.ServiceProvider.GetRequiredService<PortfolioDemoSeeder>().SeedAsync();
        Console.WriteLine("RezOps demo departments and accounts are ready.");
    }

    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapControllers();
app.Run();

public partial class Program;
