using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class LeaveAuditConfiguration : IEntityTypeConfiguration<LeaveAuditEntry>
{
    public void Configure(EntityTypeBuilder<LeaveAuditEntry> builder)
    {
        builder.ToTable("LeaveAuditEntries", table => table.HasCheckConstraint("CK_LeaveAuditEntries_Subject",
            "([ApplicationId] IS NOT NULL AND [DepartmentId] IS NULL) OR ([ApplicationId] IS NULL AND [DepartmentId] IS NOT NULL)"));
        builder.Property(entry => entry.ActorName).HasMaxLength(160);
        builder.Property(entry => entry.Detail).HasMaxLength(600);
        builder.HasIndex(entry => new { entry.ApplicationId, entry.OccurredAt });
        builder.HasIndex(entry => new { entry.Kind, entry.OccurredAt });
        builder.HasOne<LeaveApplication>().WithMany().HasForeignKey(entry => entry.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(entry => entry.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(entry => entry.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LeaveNotificationConfiguration : IEntityTypeConfiguration<LeaveNotification>
{
    public void Configure(EntityTypeBuilder<LeaveNotification> builder)
    {
        builder.ToTable("LeaveNotifications");
        builder.Property(notice => notice.RecipientAddress).HasMaxLength(256);
        builder.Property(notice => notice.Subject).HasMaxLength(200);
        builder.Property(notice => notice.Body).HasMaxLength(1000);
        builder.HasIndex(notice => new { notice.RecipientUserId, notice.CreatedAt });
        builder.HasIndex(notice => new { notice.Delivery, notice.NextAttemptAt });
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(notice => notice.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LeaveApplication>().WithMany().HasForeignKey(notice => notice.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApprovalTask>().WithMany().HasForeignKey(notice => notice.TaskId).OnDelete(DeleteBehavior.Restrict);
    }
}
