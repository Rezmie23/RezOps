namespace EmployeeLeaveManagement.Domain.Leave;

public enum LeaveStatus
{
    PendingApproval = 1,
    Cancelled = 2,
    Approved = 3,
    Rejected = 4
}

public sealed class LeaveApplication
{
    public const int MaximumReasonLength = 1000;

    private readonly List<LeaveAllocation> allocations = [];
    private LeaveApplication() { }

    public LeaveApplication(Guid employeeId, int leaveTypeId, DateOnly startDate, DateOnly endDate,
        string reason, IReadOnlyDictionary<int, int> daysByYear, DateTimeOffset submittedAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(endDate, startDate);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        reason = reason.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reason.Length, MaximumReasonLength);

        if (daysByYear.Count == 0 || daysByYear.Any(entry =>
            entry.Key < startDate.Year || entry.Key > endDate.Year || entry.Value <= 0))
        {
            throw new ArgumentException("Provide positive working days in the requested years.", nameof(daysByYear));
        }

        Id = Guid.NewGuid();
        Reference = $"LV-{Id:N}".ToUpperInvariant();
        EmployeeId = employeeId;
        LeaveTypeId = leaveTypeId;
        StartDate = startDate;
        EndDate = endDate;
        Reason = reason;
        Days = daysByYear.Values.Sum();
        allocations.AddRange(daysByYear.Select(entry => new LeaveAllocation(Id, entry.Key, entry.Value)));
        Status = LeaveStatus.PendingApproval;
        SubmittedAt = CreatedAt = UpdatedAt = submittedAt;
    }

    public Guid Id { get; private set; }
    public string Reference { get; private set; } = null!;
    public Guid EmployeeId { get; private set; }
    public int LeaveTypeId { get; private set; }
    public LeaveType LeaveType { get; private set; } = null!;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public int Days { get; private set; }
    public string Reason { get; private set; } = null!;
    public LeaveStatus Status { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<LeaveAllocation> Allocations => allocations;

    public bool TryCancel(DateTimeOffset cancelledAt)
    {
        if (Status != LeaveStatus.PendingApproval)
        {
            return false;
        }

        Status = LeaveStatus.Cancelled;
        UpdatedAt = cancelledAt;
        return true;
    }
}

public sealed class LeaveAllocation
{
    private LeaveAllocation() { }

    internal LeaveAllocation(Guid applicationId, int year, int days)
    {
        ApplicationId = applicationId;
        Year = year;
        Days = days;
    }

    public Guid ApplicationId { get; private set; }
    public int Year { get; private set; }
    public int Days { get; private set; }
}
