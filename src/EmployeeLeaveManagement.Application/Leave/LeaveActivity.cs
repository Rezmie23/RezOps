using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record AuditItem(LeaveEventKind Kind, string ActorName, DateTimeOffset OccurredAt, string? Detail);

public sealed record NotificationItem(Guid Id, Guid ApplicationId, Guid? TaskId, string Subject, string Body,
    DateTimeOffset CreatedAt, DateTimeOffset? ReadAt, EmailDelivery Delivery);

public sealed record NotificationTarget(Guid ApplicationId, Guid? TaskId);

public sealed record LeaveMessage(Guid EmployeeId, Guid ApplicationId, Guid? TaskId, string Subject, string Body,
    DateTimeOffset CreatedAt);

public interface ILeaveActivityStore
{
    Task WriteAuditAsync(Guid actorUserId, Guid? applicationId, Guid? departmentId, LeaveEventKind kind,
        DateTimeOffset occurredAt, string? detail, CancellationToken cancellationToken);
    Task WriteNotificationAsync(LeaveMessage message, CancellationToken cancellationToken);
}

public interface ILeaveActivityQueries
{
    Task<IReadOnlyList<AuditItem>> GetApplicationHistoryAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditItem>> GetRouteHistoryAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<NotificationItem>> GetInboxAsync(Guid userId, CancellationToken cancellationToken);
    Task<NotificationTarget?> OpenNotificationAsync(Guid userId, Guid id, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> MarkReadAsync(Guid userId, Guid id, DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed class RecordLeaveActivity(ILeaveActivityStore store)
{
    public async Task ApplicationAsync(Guid actorUserId, LeaveApplication application, LeaveEventKind kind,
        DateTimeOffset now, CancellationToken cancellationToken, ApprovalTask? cancelledTask = null)
    {
        await store.WriteAuditAsync(actorUserId, application.Id, null, kind, now, null, cancellationToken);

        var reference = application.Reference;
        if (kind is LeaveEventKind.Submitted or LeaveEventKind.Routed or LeaveEventKind.ManagerApproved)
        {
            var stage = kind == LeaveEventKind.ManagerApproved ? ApprovalStage.Hr : ApprovalStage.Manager;
            var task = application.ApprovalTasks.Single(entry => entry.Stage == stage);
            var review = stage == ApprovalStage.Hr ? "HR review" : "Manager review";
            await store.WriteNotificationAsync(new LeaveMessage(task.AssigneeId, application.Id, task.Id,
                $"{review} requested for {reference}", $"Leave request {reference} is ready for your review. Open your approval queue to decide.", now),
                cancellationToken);
        }

        var outcome = kind switch
        {
            LeaveEventKind.Submitted => "submitted",
            LeaveEventKind.ManagerRejected or LeaveEventKind.HrRejected => "rejected",
            LeaveEventKind.HrApproved => "approved",
            LeaveEventKind.Cancelled => "cancelled",
            _ => null
        };

        if (outcome is not null)
        {
            await store.WriteNotificationAsync(new LeaveMessage(application.EmployeeId, application.Id, null,
                $"Leave request {reference} {outcome}", $"Your leave request {reference} was {outcome}. Open My leave to view the details.", now),
                cancellationToken);
        }

        if (cancelledTask is not null)
        {
            await store.WriteNotificationAsync(new LeaveMessage(cancelledTask.AssigneeId, application.Id, cancelledTask.Id,
                $"Leave review cancelled for {reference}", $"Leave request {reference} was cancelled. Your review task is closed.", now),
                cancellationToken);
        }
    }
}
