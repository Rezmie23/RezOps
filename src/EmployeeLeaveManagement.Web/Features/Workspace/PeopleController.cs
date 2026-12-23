using System.ComponentModel.DataAnnotations;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Domain.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Workspace;

[Authorize(Roles = Roles.HrAdministrator)]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("people")]
public sealed class PeopleController(IPeopleDirectory directory) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(Guid? department, string? search, CancellationToken cancellationToken) =>
        View(await directory.GetAsync(department, search, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var staff = await directory.FindAsync(id, cancellationToken);
        return staff is null ? NotFound() : View(staff);
    }

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, WorkDetailsInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var staff = await directory.FindAsync(id, cancellationToken);
            return staff is null ? NotFound() : View(nameof(Details), staff);
        }

        if (!await directory.UpdateWorkDetailsAsync(id, input.JobTitle, input.WorkLocation, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = "Work details saved.";
        return RedirectToAction(nameof(Details), new { id });
    }
}

public sealed class WorkDetailsInput
{
    [StringLength(Employee.JobTitleLimit)]
    public string? JobTitle { get; set; }

    [StringLength(Employee.WorkLocationLimit)]
    public string? WorkLocation { get; set; }
}
