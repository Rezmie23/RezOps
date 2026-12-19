using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class ApprovalRouteConfiguration : IEntityTypeConfiguration<ApprovalRoute>
{
    public void Configure(EntityTypeBuilder<ApprovalRoute> builder)
    {
        builder.ToTable("ApprovalRoutes", table => table.HasCheckConstraint("CK_ApprovalRoutes_DistinctApprovers",
            "[ManagerId] <> [HrId]"));
        builder.HasKey(route => route.DepartmentId);
        builder.HasOne<Department>().WithOne().HasForeignKey<ApprovalRoute>(route => route.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(route => route.ManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(route => route.HrId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ApprovalTaskConfiguration : IEntityTypeConfiguration<ApprovalTask>
{
    public void Configure(EntityTypeBuilder<ApprovalTask> builder)
    {
        builder.ToTable("ApprovalTasks", table =>
        {
            table.HasCheckConstraint("CK_ApprovalTasks_Stage", "[Stage] IN (1, 2)");
            table.HasCheckConstraint("CK_ApprovalTasks_Status", "[Status] BETWEEN 1 AND 5");
        });
        builder.Property(task => task.Note).HasMaxLength(ApprovalTask.MaximumNoteLength);
        builder.HasIndex(task => new { task.ApplicationId, task.Stage }).IsUnique();
        builder.HasIndex(task => new { task.AssigneeId, task.Status, task.EnabledAt });
        builder.HasOne<Employee>().WithMany().HasForeignKey(task => task.AssigneeId).OnDelete(DeleteBehavior.Restrict);
    }
}
