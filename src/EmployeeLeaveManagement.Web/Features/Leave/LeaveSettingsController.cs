using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[Authorize(Roles = Roles.HrAdministrator)]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("leave-settings")]
public sealed class LeaveSettingsController(ILeaveAdministration settings, TimeProvider clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int? year, CancellationToken cancellationToken)
    {
        var selectedYear = year ?? clock.GetUtcNow().Year;
        return !ModelState.IsValid || selectedYear is < 1 or > 9999
            ? BadRequest("Enter a calendar year between 1 and 9999.")
            : View(await settings.GetSettingsAsync(selectedYear, cancellationToken));
    }

    [HttpPost("types/{id:int}")]
    public async Task<IActionResult> UpdateType(int id, int? days, bool isActive, int year,
        CancellationToken cancellationToken) =>
        !ModelState.IsValid || days is null or < 0 || year is < 1 or > 9999
            ? BadRequest("Enter a nonnegative annual entitlement and a valid year.")
            : RedirectResult(await settings.UpdateTypeAsync(id, days.Value, isActive, cancellationToken), year);

    [HttpPost("entitlements")]
    public async Task<IActionResult> SetEntitlement(Guid employeeId, int typeId, int year, int? days,
        CancellationToken cancellationToken) =>
        !ModelState.IsValid || employeeId == Guid.Empty || days is null or < 0 || year is < 1 or > 9999
            ? BadRequest("Select an employee, a valid year, and a nonnegative entitlement.")
            : RedirectResult(await settings.SetEntitlementAsync(employeeId, typeId, year, days.Value, cancellationToken), year);

    [HttpPost("holidays")]
    public async Task<IActionResult> AddHoliday(DateOnly? date, string? name, CancellationToken cancellationToken)
    {
        name = name?.Trim();
        if (!ModelState.IsValid || date is null || string.IsNullOrEmpty(name) || name.Length > 120)
        {
            return BadRequest("Enter a valid date and a name of up to 120 characters.");
        }

        return RedirectResult(await settings.AddHolidayAsync(date.Value, name, cancellationToken), date.Value.Year);
    }

    [HttpPost("holidays/remove")]
    public async Task<IActionResult> RemoveHoliday(DateOnly? date, CancellationToken cancellationToken) =>
        !ModelState.IsValid || date is null
            ? BadRequest("Enter a valid date.")
            : RedirectResult(await settings.RemoveHolidayAsync(date.Value, cancellationToken), date.Value.Year);

    private IActionResult RedirectResult(LeaveResult result, int year)
    {
        TempData[result.Error is null ? "Success" : "SettingsError"] = result.Message ?? "Leave settings saved.";
        return RedirectToAction(nameof(Index), new { year });
    }
}
