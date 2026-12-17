using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Leave;

[ApiController]
[Authorize(Roles = Roles.Employee)]
[Route("api/leave")]
public sealed class LeaveApiController(ILeaveQueries queries, SubmitLeaveHandler submit, CancelLeaveHandler cancel,
    TimeProvider clock) : ControllerBase
{
    [HttpGet("types")]
    public async Task<IReadOnlyList<LeaveTypeDto>> Types(CancellationToken cancellationToken) =>
        await queries.GetTypesAsync(cancellationToken);

    [HttpGet("balances")]
    public async Task<ActionResult<IReadOnlyList<LeaveBalanceDto>>> Balances(int? year, CancellationToken cancellationToken)
    {
        var selectedYear = year ?? clock.GetUtcNow().Year;
        if (selectedYear is < 1 or > 9999)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "Enter a year between 1 and 9999.");
        }

        var balances = await queries.GetBalancesAsync(User.UserId(), selectedYear, cancellationToken);
        return balances is null ? NotFound() : Ok(balances);
    }

    [HttpGet("applications")]
    public async Task<ActionResult<IReadOnlyList<LeaveSummaryDto>>> Applications(CancellationToken cancellationToken)
    {
        var applications = await queries.GetApplicationsAsync(User.UserId(), cancellationToken);
        return applications is null ? NotFound() : Ok(applications);
    }

    [HttpGet("applications/{id:guid}")]
    public async Task<ActionResult<LeaveDetailsDto>> Details(Guid id, CancellationToken cancellationToken)
    {
        var application = await queries.GetApplicationAsync(User.UserId(), id, cancellationToken);
        return application is null ? NotFound() : Ok(application);
    }

    [HttpPost("applications")]
    [ProducesResponseType<LeaveDetailsDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<LeaveDetailsDto>> Submit(LeaveInput input, CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        var result = await submit.HandleAsync(input.ToCommand(userId), cancellationToken);
        if (result.ApplicationId is not Guid id)
        {
            return Failure(result);
        }

        return CreatedAtAction(nameof(Details), new { id },
            await queries.GetApplicationAsync(userId, id, cancellationToken));
    }

    [HttpPost("applications/{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await cancel.HandleAsync(new CancelLeave(User.UserId(), id), cancellationToken);
        return result.Error is null ? NoContent() : Failure(result);
    }

    [HttpGet("antiforgery")]
    public ActionResult<LeaveFormToken> Antiforgery([FromServices] IAntiforgery antiforgery)
    {
        var token = antiforgery.GetAndStoreTokens(HttpContext);
        return new LeaveFormToken(token.HeaderName!, token.RequestToken!);
    }

    private ObjectResult Failure(LeaveResult result) =>
        Problem(statusCode: result.Error switch
        {
            LeaveError.NotFound => StatusCodes.Status404NotFound,
            LeaveError.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        }, detail: result.Message);
}

public sealed record LeaveFormToken(string HeaderName, string RequestToken);
