using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[Authorize(Roles = Roles.Employee)]
[Route("leave")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class LeaveController(ILeaveQueries queries, SubmitLeaveHandler submit, CancelLeaveHandler cancel,
    ILeaveActivityQueries activity, TimeProvider clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int? year, CancellationToken cancellationToken)
    {
        var selectedYear = year ?? clock.GetUtcNow().Year;
        if (!ModelState.IsValid || selectedYear is < 1 or > 9999)
        {
            return BadRequest("Enter a year between 1 and 9999.");
        }

        var userId = User.UserId();
        var balances = await queries.GetBalancesAsync(userId, selectedYear, cancellationToken);
        var applications = balances is null ? null : await queries.GetApplicationsAsync(userId, cancellationToken);
        return balances is null || applications is null
            ? NotFound()
            : View(new LeaveIndexModel(selectedYear, balances, applications));
    }

    [HttpGet("new")]
    public async Task<IActionResult> New(CancellationToken cancellationToken) =>
        View(new NewLeaveModel(new LeaveInput(), await queries.GetTypesAsync(cancellationToken)));

    [HttpPost("new")]
    public async Task<IActionResult> New([Bind(Prefix = "Request")] LeaveInput input, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await submit.HandleAsync(input.ToCommand(User.UserId()), cancellationToken);
            if (result.ApplicationId is Guid id)
            {
                return RedirectToAction(nameof(Details), new { id });
            }

            if (result.Error == LeaveError.NotFound)
            {
                return NotFound();
            }

            ModelState.AddModelError(string.Empty, result.Message!);
        }

        return View(new NewLeaveModel(input, await queries.GetTypesAsync(cancellationToken)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var application = await queries.GetApplicationAsync(User.UserId(), id, cancellationToken);
        if (application is null)
        {
            return NotFound();
        }

        ViewData["AuditHistory"] = await activity.GetApplicationHistoryAsync(id, cancellationToken);
        return View(application);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await cancel.HandleAsync(new CancelLeave(User.UserId(), id), cancellationToken);
        if (result.Error == LeaveError.NotFound)
        {
            return NotFound();
        }

        if (result.Error is not null)
        {
            TempData["LeaveError"] = result.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
