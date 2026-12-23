using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Configurations;

internal sealed class ErpOutboxConfiguration : IEntityTypeConfiguration<ErpOutboxMessage>
{
    public void Configure(EntityTypeBuilder<ErpOutboxMessage> builder)
    {
        builder.ToTable("ErpOutboxMessages", table =>
            table.HasCheckConstraint("CK_ErpOutboxMessages_Status", "[Status] IN (1, 2, 3) AND [Attempts] BETWEEN 0 AND 5"));
        builder.Property(entry => entry.ApplicationReference).HasMaxLength(35);
        builder.Property(entry => entry.Receipt).HasMaxLength(50);
        builder.Property(entry => entry.LastError).HasMaxLength(100);
        builder.HasIndex(entry => entry.ApplicationId).IsUnique();
        builder.HasIndex(entry => new { entry.Status, entry.NextAttemptAt });
        builder.HasOne<LeaveApplication>().WithMany().HasForeignKey(entry => entry.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MockErpReceiptConfiguration : IEntityTypeConfiguration<MockErpReceipt>
{
    public void Configure(EntityTypeBuilder<MockErpReceipt> builder)
    {
        builder.ToTable("MockErpReceipts");
        builder.HasKey(entry => entry.MessageId);
        builder.Property(entry => entry.MessageId).ValueGeneratedNever();
        builder.Property(entry => entry.ApplicationReference).HasMaxLength(35);
        builder.Property(entry => entry.Receipt).HasMaxLength(50);
    }
}
