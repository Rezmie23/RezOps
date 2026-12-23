namespace EmployeeLeaveManagement.Application.Leave;

public sealed record HolidayItem(DateOnly Date, string Name);
public sealed record StaffOption(Guid Id, string Label);
public sealed record LeaveSettings(IReadOnlyList<LeaveTypeDto> LeaveTypes, IReadOnlyList<HolidayItem> Holidays,
    IReadOnlyList<StaffOption> Employees, int Year);

public interface ILeaveAdministration
{
    Task<LeaveSettings> GetSettingsAsync(int year, CancellationToken cancellationToken);
    Task<LeaveResult> UpdateTypeAsync(int id, int days, bool isActive, CancellationToken cancellationToken);
    Task<LeaveResult> SetEntitlementAsync(Guid employeeId, int typeId, int year, int days, CancellationToken cancellationToken);
    Task<LeaveResult> AddHolidayAsync(DateOnly date, string name, CancellationToken cancellationToken);
    Task<LeaveResult> RemoveHolidayAsync(DateOnly date, CancellationToken cancellationToken);
}
