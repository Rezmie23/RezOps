namespace EmployeeLeaveManagement.Domain.Leave;

public enum ApprovalStage
{
    Manager = 1,
    Hr = 2
}

public enum ApprovalTaskStatus
{
    Waiting = 1,
    Pending = 2,
    Approved = 3,
    Rejected = 4,
    Closed = 5
}

public sealed class ApprovalTask
{
    public const int MaximumNoteLength = 1000;

    private ApprovalTask() { }

    internal ApprovalTask(Guid applicationId, Guid assigneeId, ApprovalStage stage, DateTimeOffset? enabledAt)
    {
        Id = Guid.NewGuid();
        ApplicationId = applicationId;
        AssigneeId = assigneeId;
        Stage = stage;
        Status = enabledAt.HasValue ? ApprovalTaskStatus.Pending : ApprovalTaskStatus.Waiting;
        EnabledAt = enabledAt;
    }

    public Guid Id { get; private set; }
    public Guid ApplicationId { get; private set; }
    public LeaveApplication Application { get; private set; } = null!;
    public Guid AssigneeId { get; private set; }
    public ApprovalStage Stage { get; private set; }
    public ApprovalTaskStatus Status { get; private set; }
    public DateTimeOffset? EnabledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? Note { get; private set; }

    internal void Activate(DateTimeOffset now)
    {
        Status = ApprovalTaskStatus.Pending;
        EnabledAt = now;
    }

    internal void Decide(bool approved, string? note, DateTimeOffset now)
    {
        Status = approved ? ApprovalTaskStatus.Approved : ApprovalTaskStatus.Rejected;
        Note = note;
        CompletedAt = now;
    }

    internal void Close(DateTimeOffset now)
    {
        Status = ApprovalTaskStatus.Closed;
        CompletedAt = now;
    }
}
