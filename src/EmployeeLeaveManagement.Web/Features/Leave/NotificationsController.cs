using EmployeeLeaveManagement.Application.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[Authorize(Policy = "Workforce")]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("notifications")]
public sealed class NotificationsController(ILeaveActivityQueries activity, TimeProvider clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await activity.GetInboxAsync(User.UserId(), cancellationToken));

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken) =>
        await activity.MarkReadAsync(User.UserId(), id, clock.GetUtcNow(), cancellationToken)
            ? RedirectToAction(nameof(Index))
            : NotFound();
}
