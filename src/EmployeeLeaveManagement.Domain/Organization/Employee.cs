namespace EmployeeLeaveManagement.Domain.Organization;

public sealed class Employee
{
    public const int JobTitleLimit = 100;
    public const int WorkLocationLimit = 120;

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
    public string? JobTitle { get; private set; }
    public string? WorkLocation { get; private set; }
    public Guid? ReportsToId { get; private set; }
    public Employee? ReportsTo { get; private set; }

    public void SetWorkDetails(string? jobTitle, string? workLocation)
    {
        JobTitle = OptionalText(jobTitle, JobTitleLimit);
        WorkLocation = OptionalText(workLocation, WorkLocationLimit);
    }

    public void AssignSupervisor(Guid supervisorId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(supervisorId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(supervisorId, Id);
        ReportsToId = supervisorId;
    }

    private static string? OptionalText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, maxLength);
        return trimmed;
    }
}
