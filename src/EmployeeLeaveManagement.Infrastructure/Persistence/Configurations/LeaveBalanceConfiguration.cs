using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.ToTable("LeaveBalances", table =>
        {
            table.HasCheckConstraint("CK_LeaveBalances_Amounts", "[Entitlement] >= 0 AND [UsedDays] BETWEEN 0 AND [Entitlement]");
            table.HasCheckConstraint("CK_LeaveBalances_Year", "[Year] BETWEEN 1 AND 9999");
        });
        builder.HasKey(balance => new { balance.EmployeeId, balance.LeaveTypeId, balance.Year });
        builder.Ignore(balance => balance.RemainingDays);
        builder.HasOne<Employee>().WithMany().HasForeignKey(balance => balance.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LeaveType>().WithMany().HasForeignKey(balance => balance.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
