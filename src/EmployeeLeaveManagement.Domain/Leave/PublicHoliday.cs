namespace EmployeeLeaveManagement.Domain.Leave;

public sealed class PublicHoliday(DateOnly date, string name)
{
    public DateOnly Date { get; private set; } = date;
    public string Name { get; private set; } = name;
}
