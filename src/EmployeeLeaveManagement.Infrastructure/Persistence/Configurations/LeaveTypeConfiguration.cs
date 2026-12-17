using EmployeeLeaveManagement.Domain.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> builder)
    {
        builder.ToTable("LeaveTypes", table =>
            table.HasCheckConstraint("CK_LeaveTypes_Entitlement", "[DefaultAnnualEntitlement] >= 0"));
        builder.Property(type => type.Code).HasMaxLength(20).IsRequired();
        builder.Property(type => type.Name).HasMaxLength(100).IsRequired();
        builder.HasIndex(type => type.Code).IsUnique();
    }
}
