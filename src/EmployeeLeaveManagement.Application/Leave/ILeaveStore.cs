using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public interface ILeaveStore
{
    Task<LeaveResult> ExecuteForEmployeeAsync(Guid userId, Func<Guid, CancellationToken, Task<LeaveResult>> command,
        CancellationToken cancellationToken);
    Task<LeaveType?> FindTypeAsync(int id, CancellationToken cancellationToken);
    Task<ApprovalRoute?> FindRouteAsync(Guid employeeId, CancellationToken cancellationToken);
    Task<bool> HasOverlapAsync(Guid employeeId, DateOnly start, DateOnly end, CancellationToken cancellationToken);
    Task<IReadOnlySet<DateOnly>> GetHolidaysAsync(DateOnly start, DateOnly end, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<int, LeaveBalance>> GetBalancesAsync(Guid employeeId, int leaveTypeId,
        int startYear, int endYear, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<int, int>> GetPendingDaysAsync(Guid employeeId, int leaveTypeId,
        int startYear, int endYear, CancellationToken cancellationToken);
    Task<LeaveApplication?> FindApplicationAsync(Guid employeeId, Guid id, CancellationToken cancellationToken);
    void AddBalance(LeaveBalance balance);
    void AddApplication(LeaveApplication application);
}

public enum LeaveError
{
    Invalid,
    NotFound,
    Conflict
}

public sealed record LeaveResult(Guid? ApplicationId, LeaveError? Error, string? Message)
{
    public static LeaveResult Success(Guid id) => new(id, null, null);
    public static LeaveResult Failure(LeaveError error, string message) => new(null, error, message);
}
