using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Identity;
using EmployeeLeaveManagement.Infrastructure.Leave;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Persistence;

public sealed class FlowDbContext(DbContextOptions<FlowDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveApplication> LeaveApplications => Set<LeaveApplication>();
    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();
    public DbSet<ApprovalRoute> ApprovalRoutes => Set<ApprovalRoute>();
    public DbSet<ApprovalTask> ApprovalTasks => Set<ApprovalTask>();
    public DbSet<LeaveAuditEntry> LeaveAuditEntries => Set<LeaveAuditEntry>();
    public DbSet<LeaveNotification> LeaveNotifications => Set<LeaveNotification>();
    public DbSet<ErpOutboxMessage> ErpOutboxMessages => Set<ErpOutboxMessage>();
    public DbSet<MockErpReceipt> MockErpReceipts => Set<MockErpReceipt>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(FlowDbContext).Assembly);
    }
}
