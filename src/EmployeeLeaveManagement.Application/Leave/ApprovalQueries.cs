using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record ApprovalReviewer(Guid UserId, bool IsManager, bool IsHr);

public sealed record ApprovalQueueItem(Guid Id, string Reference, string EmployeeName, string LeaveType,
    DateOnly StartDate, DateOnly EndDate, int Days, ApprovalStage Stage);

public sealed record ApprovalDetails(ApprovalQueueItem Item, string Reason, ApprovalTaskStatus Status, Guid ApplicationId,
    IReadOnlyList<ApprovalProgress> Progress);

public sealed record ApprovalProgress(ApprovalStage Stage, ApprovalTaskStatus Status, DateTimeOffset? CompletedAt, string? Note);

public interface IApprovalQueries
{
    Task<IReadOnlyList<ApprovalQueueItem>> GetQueueAsync(ApprovalReviewer reviewer, CancellationToken cancellationToken);
    Task<ApprovalDetails?> GetDetailsAsync(ApprovalReviewer reviewer, Guid id, CancellationToken cancellationToken);
}
