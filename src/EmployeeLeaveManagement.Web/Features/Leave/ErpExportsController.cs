using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[Authorize(Roles = Roles.HrAdministrator)]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("erp-exports")]
public sealed class ErpExportsController(IErpExports exports, TimeProvider clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await exports.GetRecentAsync(cancellationToken));

    [HttpPost("{id:guid}/retry")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken)
    {
        if (!await exports.RetryAsync(id, clock.GetUtcNow(), cancellationToken))
        {
            return Conflict("Only failed exports can be retried.");
        }

        TempData["ErpMessage"] = "Export queued for retry.";
        return RedirectToAction(nameof(Index));
    }
}
