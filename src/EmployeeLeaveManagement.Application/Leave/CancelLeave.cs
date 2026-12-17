namespace EmployeeLeaveManagement.Application.Leave;

public sealed record CancelLeave(Guid UserId, Guid ApplicationId);

public sealed class CancelLeaveHandler(ILeaveStore store, TimeProvider clock)
{
    public Task<LeaveResult> HandleAsync(CancelLeave command, CancellationToken cancellationToken) =>
        store.ExecuteForEmployeeAsync(command.UserId, async (employeeId, token) =>
        {
            var application = await store.FindApplicationAsync(employeeId, command.ApplicationId, token);
            if (application is null)
            {
                return LeaveResult.Failure(LeaveError.NotFound, "Leave application was not found.");
            }

            return application.TryCancel(clock.GetUtcNow())
                ? LeaveResult.Success(application.Id)
                : LeaveResult.Failure(LeaveError.Conflict, "Only pending applications may be cancelled.");
        }, cancellationToken);
}
