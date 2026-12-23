using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record ErpLeaveAllocation(int Year, int Days);

public sealed record ErpLeavePayload(int SchemaVersion, string Reference, string EmployeeNumber, string LeaveTypeCode,
    DateOnly StartDate, DateOnly EndDate, int WorkingDays, IReadOnlyList<ErpLeaveAllocation> Allocations, DateTimeOffset ApprovedAt);

public sealed record ErpExportItem(Guid Id, string ApplicationReference, ErpExportStatus Status, int Attempts,
    DateTimeOffset CreatedAt, DateTimeOffset NextAttemptAt, DateTimeOffset? DeliveredAt, string? Receipt, string? LastError);

public interface IErpExports
{
    Task EnqueueAsync(LeaveApplication application, DateTimeOffset approvedAt, CancellationToken cancellationToken);
    Task<IReadOnlyList<ErpExportItem>> GetRecentAsync(CancellationToken cancellationToken);
    Task<bool> RetryAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken);
}
