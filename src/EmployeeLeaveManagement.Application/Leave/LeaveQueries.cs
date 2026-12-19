using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record LeaveTypeDto(int Id, string Code, string Name, int DefaultAnnualEntitlement, bool IsActive);

public sealed record LeaveBalanceDto(int LeaveTypeId, string LeaveType, int Year,
    int Entitlement, int UsedDays, int PendingDays, bool IsActive)
{
    public int RemainingDays => Entitlement - UsedDays;
    public int AvailableDays => RemainingDays - PendingDays;
}

public sealed record LeaveSummaryDto(Guid Id, string Reference, string LeaveType, DateOnly StartDate,
    DateOnly EndDate, int Days, LeaveStatus Status, DateTimeOffset SubmittedAt);

public sealed record LeaveDetailsDto(Guid Id, string Reference, string LeaveType, DateOnly StartDate,
    DateOnly EndDate, int Days, string Reason, LeaveStatus Status, DateTimeOffset SubmittedAt,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ApprovalProgress> ApprovalProgress);

public interface ILeaveQueries
{
    Task<IReadOnlyList<LeaveTypeDto>> GetTypesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<LeaveBalanceDto>?> GetBalancesAsync(Guid userId, int year, CancellationToken cancellationToken);
    Task<IReadOnlyList<LeaveSummaryDto>?> GetApplicationsAsync(Guid userId, CancellationToken cancellationToken);
    Task<LeaveDetailsDto?> GetApplicationAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}
