using EmployeeLeaveManagement.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments");
        builder.Property(department => department.Code).HasMaxLength(20).IsRequired();
        builder.Property(department => department.Name).HasMaxLength(120).IsRequired();
        builder.HasIndex(department => department.Code).IsUnique();
    }
}
