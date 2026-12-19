using EmployeeLeaveManagement.Domain.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class LeaveApplicationConfiguration : IEntityTypeConfiguration<LeaveApplication>
{
    public void Configure(EntityTypeBuilder<LeaveApplication> builder)
    {
        builder.ToTable("LeaveApplications", table =>
        {
            table.HasCheckConstraint("CK_LeaveApplications_Dates", "[StartDate] <= [EndDate]");
            table.HasCheckConstraint("CK_LeaveApplications_Days", "[Days] > 0");
            table.HasCheckConstraint("CK_LeaveApplications_Status", "[Status] IN (1, 2, 3, 4)");
        });
        builder.Property(application => application.Reference).HasMaxLength(35).IsRequired();
        builder.Property(application => application.Reason).HasMaxLength(LeaveApplication.MaximumReasonLength).IsRequired();
        builder.HasIndex(application => application.Reference).IsUnique();
        builder.HasIndex(application => new { application.EmployeeId, application.Status, application.StartDate });
        builder.HasIndex(application => new { application.EmployeeId, application.SubmittedAt });
        builder.HasOne(application => application.Employee).WithMany()
            .HasForeignKey(application => application.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(application => application.LeaveType).WithMany()
            .HasForeignKey(application => application.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(application => application.Allocations).WithOne()
            .HasForeignKey(allocation => allocation.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(application => application.Allocations).HasField("allocations");
        builder.HasMany(application => application.ApprovalTasks).WithOne(task => task.Application)
            .HasForeignKey(task => task.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(application => application.ApprovalTasks).HasField("approvalTasks");
    }
}

internal sealed class LeaveAllocationConfiguration : IEntityTypeConfiguration<LeaveAllocation>
{
    public void Configure(EntityTypeBuilder<LeaveAllocation> builder)
    {
        builder.ToTable("LeaveAllocations", table =>
        {
            table.HasCheckConstraint("CK_LeaveAllocations_Days", "[Days] > 0");
            table.HasCheckConstraint("CK_LeaveAllocations_Year", "[Year] BETWEEN 1 AND 9999");
        });
        builder.HasKey(allocation => new { allocation.ApplicationId, allocation.Year });
    }
}
