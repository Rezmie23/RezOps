namespace EmployeeLeaveManagement.Application.Employees;

public sealed record DepartmentOption(Guid Id, string Code, string Name);
public sealed record StaffMember(Guid Id, string Number, string FullName, string Department, string? JobTitle,
    string? WorkLocation, string? Supervisor, string? SignInEmail);

public sealed record PeopleDirectory(IReadOnlyList<DepartmentOption> Departments, IReadOnlyList<StaffMember> Staff,
    Guid? DepartmentId, string? Search);

public interface IPeopleDirectory
{
    Task<PeopleDirectory> GetAsync(Guid? departmentId, string? search, CancellationToken cancellationToken);
    Task<StaffMember?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> UpdateWorkDetailsAsync(Guid id, string? jobTitle, string? workLocation, CancellationToken cancellationToken);
}
