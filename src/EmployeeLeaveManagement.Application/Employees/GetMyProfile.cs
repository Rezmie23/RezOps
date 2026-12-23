namespace EmployeeLeaveManagement.Application.Employees;

public sealed record GetMyProfile(Guid UserId);

public sealed record EmployeeProfile(string Number, string FullName, string Department,
    string? JobTitle, string? WorkLocation, string? Supervisor);

public interface IGetMyProfileHandler
{
    Task<EmployeeProfile?> HandleAsync(GetMyProfile query, CancellationToken cancellationToken);
}
