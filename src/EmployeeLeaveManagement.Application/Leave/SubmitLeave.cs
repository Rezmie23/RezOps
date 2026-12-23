using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record SubmitLeave(Guid UserId, int LeaveTypeId, DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed class SubmitLeaveHandler(ILeaveStore store, RecordLeaveActivity activity, TimeProvider clock)
{
    public Task<LeaveResult> HandleAsync(SubmitLeave command, CancellationToken cancellationToken)
    {
        if (command.StartDate == default || command.EndDate == default || command.EndDate < command.StartDate)
        {
            return Task.FromResult(LeaveResult.Failure(LeaveError.Invalid,
                "Select valid dates. The end date must be on or after the start date."));
        }

        var reason = command.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > LeaveApplication.MaximumReasonLength)
        {
            return Task.FromResult(LeaveResult.Failure(LeaveError.Invalid,
                $"Enter a reason of up to {LeaveApplication.MaximumReasonLength} characters."));
        }

        return store.ExecuteForEmployeeAsync(command.UserId, (employeeId, token) =>
            SubmitAsync(employeeId, command, reason, token), cancellationToken);
    }

    private async Task<LeaveResult> SubmitAsync(Guid employeeId, SubmitLeave command, string reason,
        CancellationToken cancellationToken)
    {
        var type = await store.FindTypeAsync(command.LeaveTypeId, cancellationToken);
        if (type is null || !type.IsActive)
        {
            return LeaveResult.Failure(LeaveError.Invalid, "Select an active leave type.");
        }

        var holidays = await store.GetHolidaysAsync(command.StartDate, command.EndDate, cancellationToken);
        var daysByYear = WorkingDays.CountByYear(command.StartDate, command.EndDate, holidays);
        if (daysByYear.Count == 0)
        {
            return LeaveResult.Failure(LeaveError.Invalid, "Select a date range containing at least one working day.");
        }

        if (await store.HasOverlapAsync(employeeId, command.StartDate, command.EndDate, cancellationToken))
        {
            return LeaveResult.Failure(LeaveError.Conflict, "The dates overlap an existing leave application.");
        }

        var balances = await store.GetBalancesAsync(employeeId, type.Id, command.StartDate.Year,
            command.EndDate.Year, cancellationToken);
        var pendingDays = await store.GetPendingDaysAsync(employeeId, type.Id, command.StartDate.Year,
            command.EndDate.Year, cancellationToken);

        foreach (var (year, days) in daysByYear)
        {
            var balance = balances.GetValueOrDefault(year);
            var available = (balance?.RemainingDays ?? type.DefaultAnnualEntitlement) - pendingDays.GetValueOrDefault(year);
            if (days > available)
            {
                return LeaveResult.Failure(LeaveError.Conflict,
                    $"This request exceeds the available balance of {available} for {type.Name} in {year}.");
            }
        }

        var route = await store.FindRouteAsync(employeeId, cancellationToken);
        var now = clock.GetUtcNow();
        var application = new LeaveApplication(employeeId, type.Id, command.StartDate, command.EndDate,
            reason, daysByYear, now);
        if (route is null || !application.TryStartApproval(route, now))
        {
            return LeaveResult.Failure(LeaveError.Conflict,
                "Your department needs a valid approval route. Contact HR before submitting.");
        }

        foreach (var year in daysByYear.Keys.Where(year => !balances.ContainsKey(year)))
        {
            store.AddBalance(new LeaveBalance(employeeId, type.Id, year, type.DefaultAnnualEntitlement));
        }

        store.AddApplication(application);
        await activity.ApplicationAsync(command.UserId, application, LeaveEventKind.Submitted, now, cancellationToken);
        return LeaveResult.Success(application.Id);
    }
}
