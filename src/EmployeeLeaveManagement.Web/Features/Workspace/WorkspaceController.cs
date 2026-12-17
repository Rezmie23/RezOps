using System.Security.Claims;
using EmployeeLeaveManagement.Application.Employees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Workspace;

public sealed class WorkspaceController(IGetMyProfileHandler profiles) : Controller
{
    [HttpGet("/")]
    [AllowAnonymous]
    public IActionResult Home() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction(nameof(Index)) : RedirectToAction("Login", "Account");

    [HttpGet("/workspace")]
    [Authorize(Policy = "Workforce")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Forbid();
        }

        var profile = await profiles.HandleAsync(new GetMyProfile(userId), cancellationToken);
        if (profile is null)
        {
            return NotFound();
        }

        return View(profile);
    }

    [Route("/error")]
    [AllowAnonymous]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return Problem("The request could not be completed.");
    }
}
