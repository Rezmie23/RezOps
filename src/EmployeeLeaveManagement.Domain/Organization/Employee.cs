namespace EmployeeLeaveManagement.Domain.Organization;

public sealed class Employee
{
    private Employee() { }

    public Employee(Guid userId, string number, string fullName, Guid departmentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(departmentId, Guid.Empty);
        Id = Guid.NewGuid();
        UserId = userId;
        Number = number.Trim().ToUpperInvariant();
        FullName = fullName.Trim();
        DepartmentId = departmentId;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Number { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public Guid DepartmentId { get; private set; }
    public Department Department { get; private set; } = null!;
}
