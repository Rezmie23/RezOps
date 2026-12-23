namespace EmployeeLeaveManagement.Domain.Leave;

public enum LeaveEventKind
{
    Submitted = 1,
    Routed = 2,
    ManagerApproved = 3,
    ManagerRejected = 4,
    HrApproved = 5,
    HrRejected = 6,
    Cancelled = 7,
    RouteConfigured = 8
}

public sealed class LeaveAuditEntry(Guid? applicationId, Guid? departmentId, Guid actorUserId, string actorName,
    LeaveEventKind kind, DateTimeOffset occurredAt, string? detail)
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? ApplicationId { get; private set; } = applicationId;
    public Guid? DepartmentId { get; private set; } = departmentId;
    public Guid ActorUserId { get; private set; } = actorUserId;
    public string ActorName { get; private set; } = actorName;
    public LeaveEventKind Kind { get; private set; } = kind;
    public DateTimeOffset OccurredAt { get; private set; } = occurredAt;
    public string? Detail { get; private set; } = detail;
}

public enum EmailDelivery
{
    InboxOnly = 1,
    Queued = 2,
    Sent = 3,
    Failed = 4
}

public sealed class LeaveNotification(Guid recipientUserId, string? recipientAddress, Guid applicationId,
    Guid? taskId, string subject, string body, DateTimeOffset createdAt, EmailDelivery delivery)
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid RecipientUserId { get; private set; } = recipientUserId;
    public string? RecipientAddress { get; private set; } = recipientAddress;
    public Guid ApplicationId { get; private set; } = applicationId;
    public Guid? TaskId { get; private set; } = taskId;
    public string Subject { get; private set; } = subject;
    public string Body { get; private set; } = body;
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
    public DateTimeOffset? ReadAt { get; private set; }
    public EmailDelivery Delivery { get; private set; } = delivery;
    public int Attempts { get; private set; }
    public DateTimeOffset NextAttemptAt { get; private set; } = createdAt;
    public DateTimeOffset? SentAt { get; private set; }

    public void MarkSent(DateTimeOffset now)
    {
        Attempts++;
        SentAt = now;
        Delivery = EmailDelivery.Sent;
    }

    public void MarkDeliveryFailure(DateTimeOffset now)
    {
        Attempts++;
        if (Attempts >= 5)
        {
            Delivery = EmailDelivery.Failed;
            return;
        }

        NextAttemptAt = now.AddMinutes(Math.Pow(2, Attempts - 1));
    }
}
