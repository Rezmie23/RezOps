using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed partial class SqlLeaveStore
{
    public async Task<LeaveSettings> GetSettingsAsync(int year, CancellationToken cancellationToken)
    {
        var types = await database.LeaveTypes.OrderBy(type => type.Id)
            .Select(type => new LeaveTypeDto(type.Id, type.Code, type.Name, type.DefaultAnnualEntitlement, type.IsActive))
            .ToListAsync(cancellationToken);
        var first = new DateOnly(year, 1, 1);
        var last = new DateOnly(year, 12, 31);
        var holidays = await database.PublicHolidays.Where(holiday => holiday.Date >= first && holiday.Date <= last)
            .OrderBy(holiday => holiday.Date).Select(holiday => new HolidayItem(holiday.Date, holiday.Name))
            .ToListAsync(cancellationToken);
        var employees = await database.Employees.OrderBy(employee => employee.FullName)
            .Select(employee => new StaffOption(employee.Id, employee.FullName + " (" + employee.Number + ")"))
            .ToListAsync(cancellationToken);
        return new LeaveSettings(types, holidays, employees, year);
    }

    public Task<LeaveResult> UpdateTypeAsync(int id, int days, bool isActive, CancellationToken cancellationToken) =>
        ExecuteLockedAsync($"LeaveTypeSettings:{id}", async token =>
        {
            var type = await database.LeaveTypes.FindAsync([id], token);
            if (type is null)
            {
                return LeaveResult.Failure(LeaveError.NotFound, "Leave type not found.");
            }

            type.Configure(days, isActive);
            return LeaveResult.Success(Guid.Empty);
        }, cancellationToken);

    public Task<LeaveResult> SetEntitlementAsync(Guid employeeId, int typeId, int year, int days,
        CancellationToken cancellationToken) =>
        ExecuteLockedAsync(EmployeeLock(employeeId), async token =>
        {
            if (!await database.Employees.AnyAsync(employee => employee.Id == employeeId, token)
                || !await database.LeaveTypes.AnyAsync(type => type.Id == typeId, token))
            {
                return LeaveResult.Failure(LeaveError.NotFound, "Employee or leave type not found.");
            }

            var balance = await database.LeaveBalances.FindAsync([employeeId, typeId, year], token);
            var pending = await GetPendingDaysAsync(employeeId, typeId, year, year, token);
            var reserved = pending.GetValueOrDefault(year);
            if (days - (balance?.UsedDays ?? 0) < reserved)
            {
                return LeaveResult.Failure(LeaveError.Conflict, "The entitlement must cover used and pending days.");
            }

            if (balance is null)
            {
                database.LeaveBalances.Add(new LeaveBalance(employeeId, typeId, year, days));
            }
            else
            {
                balance.SetEntitlement(days);
            }

            return LeaveResult.Success(employeeId);
        }, cancellationToken);

    public Task<LeaveResult> AddHolidayAsync(DateOnly date, string name, CancellationToken cancellationToken) =>
        ExecuteLockedAsync($"LeaveHoliday:{date.DayNumber}", async token =>
        {
            if (await database.PublicHolidays.AnyAsync(holiday => holiday.Date == date, token))
            {
                return LeaveResult.Failure(LeaveError.Conflict, "A public holiday already exists on that date.");
            }

            database.PublicHolidays.Add(new PublicHoliday(date, name));
            return LeaveResult.Success(Guid.Empty);
        }, cancellationToken);

    public Task<LeaveResult> RemoveHolidayAsync(DateOnly date, CancellationToken cancellationToken) =>
        ExecuteLockedAsync($"LeaveHoliday:{date.DayNumber}", async token =>
        {
            var holiday = await database.PublicHolidays.FindAsync([date], token);
            if (holiday is null)
            {
                return LeaveResult.Failure(LeaveError.NotFound, "Public holiday not found.");
            }

            database.PublicHolidays.Remove(holiday);
            return LeaveResult.Success(Guid.Empty);
        }, cancellationToken);
}
