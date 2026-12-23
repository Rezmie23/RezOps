using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record DecideApproval(ApprovalReviewer Reviewer, Guid TaskId, bool Approve, string? Note);

public interface IApprovalStore
{
    Task<LeaveResult> ExecuteForTaskAsync(ApprovalReviewer reviewer, Guid taskId,
        Func<ApprovalTask, CancellationToken, Task<LeaveResult>> decide, CancellationToken cancellationToken);
}

public sealed class DecideApprovalHandler(IApprovalStore approvals, ILeaveStore leave, RecordLeaveActivity activity,
    IErpExports exports, TimeProvider clock)
{
    public Task<LeaveResult> HandleAsync(DecideApproval command, CancellationToken cancellationToken)
    {
        var note = command.Note?.Trim();
        if (note?.Length > ApprovalTask.MaximumNoteLength)
        {
            return Task.FromResult(LeaveResult.Failure(LeaveError.Invalid,
                $"Enter a note of up to {ApprovalTask.MaximumNoteLength} characters."));
        }

        return approvals.ExecuteForTaskAsync(command.Reviewer, command.TaskId,
            (task, token) => DecideAsync(command.Reviewer.UserId, task, command.Approve, note, token), cancellationToken);
    }

    private async Task<LeaveResult> DecideAsync(Guid actorUserId, ApprovalTask task, bool approve, string? note,
        CancellationToken cancellationToken)
    {
        var application = task.Application;
        if (application.Status != LeaveStatus.PendingApproval || task.Status != ApprovalTaskStatus.Pending)
        {
            return LeaveResult.Failure(LeaveError.Conflict, "This task is no longer awaiting your decision.");
        }

        if (approve && task.Stage == ApprovalStage.Hr)
        {
            var balances = await leave.GetBalancesAsync(application.EmployeeId, application.LeaveTypeId,
                application.StartDate.Year, application.EndDate.Year, cancellationToken);

            if (application.Allocations.Count == 0 || application.Allocations.Any(allocation =>
                !balances.TryGetValue(allocation.Year, out var balance) || balance.RemainingDays < allocation.Days))
            {
                return LeaveResult.Failure(LeaveError.Conflict, "A recorded annual balance cannot cover this application.");
            }

            foreach (var allocation in application.Allocations)
            {
                balances[allocation.Year].UseDays(allocation.Days);
            }
        }

        var now = clock.GetUtcNow();
        if (!application.TryDecide(task.Id, approve, note, now))
        {
            return LeaveResult.Failure(LeaveError.Conflict, "This task is no longer awaiting your decision.");
        }

        var kind = (task.Stage, approve) switch
        {
            (ApprovalStage.Manager, true) => LeaveEventKind.ManagerApproved,
            (ApprovalStage.Manager, false) => LeaveEventKind.ManagerRejected,
            (ApprovalStage.Hr, true) => LeaveEventKind.HrApproved,
            _ => LeaveEventKind.HrRejected
        };
        await activity.ApplicationAsync(actorUserId, application, kind, now, cancellationToken);
        if (kind == LeaveEventKind.HrApproved)
        {
            await exports.EnqueueAsync(application, now, cancellationToken);
        }

        return LeaveResult.Success(application.Id);
    }
}
