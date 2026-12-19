using System.ComponentModel.DataAnnotations;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[Authorize(Roles = Roles.Manager + "," + Roles.HrAdministrator)]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("approvals")]
public sealed class ApprovalsController(IApprovalQueries queries, DecideApprovalHandler decide) : Controller
{
    private ApprovalReviewer Reviewer => new(User.UserId(), User.IsInRole(Roles.Manager),
        User.IsInRole(Roles.HrAdministrator));

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await queries.GetQueueAsync(Reviewer, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var details = await queries.GetDetailsAsync(Reviewer, id, cancellationToken);
        return details is null ? NotFound() : View(details);
    }

    [HttpPost("{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, ApprovalDecisionInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || input.Decision is not ("approve" or "reject"))
        {
            return BadRequest("Select a decision and enter a valid note.");
        }

        var result = await decide.HandleAsync(new DecideApproval(Reviewer, id, input.Decision == "approve", input.Note),
            cancellationToken);
        if (result.Error == LeaveError.NotFound)
        {
            return NotFound();
        }

        if (result.Error is not null)
        {
            var details = await queries.GetDetailsAsync(Reviewer, id, cancellationToken);
            if (details is null)
            {
                return NotFound();
            }

            ViewData["DecisionError"] = result.Message;
            Response.StatusCode = result.Error == LeaveError.Conflict
                ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
            return View(nameof(Details), details);
        }

        TempData["ApprovalMessage"] = input.Decision == "approve" ? "Approval saved." : "Rejection saved.";
        return RedirectToAction(nameof(Index));
    }
}

public sealed class ApprovalDecisionInput
{
    public string? Decision { get; set; }

    [StringLength(ApprovalTask.MaximumNoteLength)]
    public string? Note { get; set; }
}
