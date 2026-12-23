namespace EmployeeLeaveManagement.Domain.Leave;

public enum ErpExportStatus
{
    Pending = 1,
    Delivered = 2,
    Failed = 3
}

public sealed class ErpOutboxMessage(Guid applicationId, string applicationReference, string payload,
    DateTimeOffset createdAt)
{
    public const int RetryLimit = 5;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ApplicationId { get; private set; } = applicationId;
    public string ApplicationReference { get; private set; } = applicationReference;
    public string Payload { get; private set; } = payload;
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
    public DateTimeOffset NextAttemptAt { get; private set; } = createdAt;
    public int Attempts { get; private set; }
    public ErpExportStatus Status { get; private set; } = ErpExportStatus.Pending;
    public DateTimeOffset? DeliveredAt { get; private set; }
    public string? Receipt { get; private set; }
    public string? LastError { get; private set; }

    public void Deliver(string receipt, DateTimeOffset now)
    {
        Attempts++;
        DeliveredAt = now;
        Receipt = receipt;
        LastError = null;
        Status = ErpExportStatus.Delivered;
    }

    public void RecordFailure(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error;
        if (Attempts >= RetryLimit)
        {
            Status = ErpExportStatus.Failed;
        }
        else
        {
            NextAttemptAt = now.AddSeconds(5 * Math.Pow(2, Attempts - 1));
        }
    }
}
