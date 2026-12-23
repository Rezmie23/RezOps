using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record CancelLeave(Guid UserId, Guid ApplicationId);

public sealed class CancelLeaveHandler(ILeaveStore store, RecordLeaveActivity activity, TimeProvider clock)
{
    public Task<LeaveResult> HandleAsync(CancelLeave command, CancellationToken cancellationToken) =>
        store.ExecuteForEmployeeAsync(command.UserId, async (employeeId, token) =>
        {
            var application = await store.FindApplicationAsync(employeeId, command.ApplicationId, token);
            if (application is null)
            {
                return LeaveResult.Failure(LeaveError.NotFound, "Leave application was not found.");
            }

            var pendingTask = application.ApprovalTasks.SingleOrDefault(task => task.Status == ApprovalTaskStatus.Pending);
            var now = clock.GetUtcNow();
            if (!application.TryCancel(now))
            {
                return LeaveResult.Failure(LeaveError.Conflict, "Only pending applications may be cancelled.");
            }

            await activity.ApplicationAsync(command.UserId, application, LeaveEventKind.Cancelled, now, token, pendingTask);
            return LeaveResult.Success(application.Id);
        }, cancellationToken);
}
