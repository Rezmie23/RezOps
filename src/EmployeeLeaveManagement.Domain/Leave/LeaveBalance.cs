namespace EmployeeLeaveManagement.Domain.Leave;

public sealed class LeaveBalance
{
    private LeaveBalance() { }

    public LeaveBalance(Guid employeeId, int leaveTypeId, int year, int entitlement)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfNegative(entitlement);

        EmployeeId = employeeId;
        LeaveTypeId = leaveTypeId;
        Year = year;
        Entitlement = entitlement;
    }

    public Guid EmployeeId { get; private set; }
    public int LeaveTypeId { get; private set; }
    public int Year { get; private set; }
    public int Entitlement { get; private set; }
    public int UsedDays { get; private set; }
    public int RemainingDays => Entitlement - UsedDays;

    public void SetEntitlement(int days)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, UsedDays);
        Entitlement = days;
    }

    public void UseDays(int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, RemainingDays);
        UsedDays += days;
    }
}
