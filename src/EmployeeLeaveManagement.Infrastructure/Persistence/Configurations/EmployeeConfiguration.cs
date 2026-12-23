using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");
        builder.Property(employee => employee.Number).HasMaxLength(20).IsRequired();
        builder.Property(employee => employee.FullName).HasMaxLength(160).IsRequired();
        builder.Property(employee => employee.JobTitle).HasMaxLength(Employee.JobTitleLimit);
        builder.Property(employee => employee.WorkLocation).HasMaxLength(Employee.WorkLocationLimit);
        builder.HasOne(employee => employee.ReportsTo).WithMany()
            .HasForeignKey(employee => employee.ReportsToId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(employee => employee.Number).IsUnique();
        builder.HasOne(employee => employee.Department).WithMany()
            .HasForeignKey(employee => employee.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithOne()
            .HasForeignKey<Employee>(employee => employee.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
