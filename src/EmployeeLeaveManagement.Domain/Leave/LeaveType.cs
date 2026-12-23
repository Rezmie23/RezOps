namespace EmployeeLeaveManagement.Domain.Leave;

public sealed class LeaveType
{
    private LeaveType() { }

    public int Id { get; private set; }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public int DefaultAnnualEntitlement { get; private set; }

    public void Configure(int days, bool isActive)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        DefaultAnnualEntitlement = days;
        IsActive = isActive;
    }
}
