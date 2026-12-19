using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[Authorize(Roles = Roles.HrAdministrator)]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("approval-routes")]
public sealed class ApprovalRoutesController(IApprovalRoutes routes, ConfigureApprovalRouteHandler configure) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await routes.GetOptionsAsync(cancellationToken));

    [HttpPost("")]
    public async Task<IActionResult> Save(Guid departmentId, Guid managerId, Guid hrId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest("The approval route contains an invalid identifier.");
        }

        var result = await configure.HandleAsync(new ConfigureApprovalRoute(departmentId, managerId, hrId),
            cancellationToken);
        if (result.Error is not null)
        {
            ViewData["RouteError"] = result.Message;
            Response.StatusCode = result.Error == LeaveError.Conflict
                ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
            return View(nameof(Index), await routes.GetOptionsAsync(cancellationToken));
        }

        TempData["RouteMessage"] = "Approval route saved.";
        return RedirectToAction(nameof(Index));
    }
}
