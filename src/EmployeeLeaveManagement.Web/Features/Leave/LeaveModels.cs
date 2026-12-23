using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Web.Features.Leave;

public sealed class LeaveInput
{
    [Display(Name = "Leave type"), Range(1, int.MaxValue, ErrorMessage = "Select a leave type.")]
    public int LeaveTypeId { get; set; }

    [Display(Name = "Start date"), Required]
    public DateOnly? StartDate { get; set; }

    [Display(Name = "End date"), Required]
    public DateOnly? EndDate { get; set; }

    [Required, StringLength(LeaveApplication.MaximumReasonLength)]
    public string? Reason { get; set; }

    public SubmitLeave ToCommand(Guid userId) => new(userId, LeaveTypeId,
        StartDate.GetValueOrDefault(), EndDate.GetValueOrDefault(), Reason);
}

public sealed record LeaveIndexModel(int Year, IReadOnlyList<LeaveBalanceDto> Balances,
    IReadOnlyList<LeaveSummaryDto> Applications);

public sealed record NewLeaveModel(LeaveInput Request, IReadOnlyList<LeaveTypeDto> Types);

internal static class LeavePresentation
{
    public static Guid UserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    public static string Label(this LeaveStatus status) =>
        status == LeaveStatus.PendingApproval ? "Pending Approval" : status.ToString();

    public static string CssClass(this LeaveStatus status) => status switch
    {
        LeaveStatus.Approved => "status-approved",
        LeaveStatus.Rejected => "status-rejected",
        LeaveStatus.Cancelled => "status-neutral",
        _ => "status-pending"
    };

    public static string Label(this ApprovalStage stage) =>
        stage == ApprovalStage.Manager ? "Manager review" : "HR review";

    public static string Label(this ApprovalTaskStatus status) => status switch
    {
        ApprovalTaskStatus.Waiting => "Awaiting prior review",
        ApprovalTaskStatus.Pending => "Awaiting decision",
        _ => status.ToString()
    };

    public static string Label(this LeaveEventKind kind) => kind switch
    {
        LeaveEventKind.ManagerApproved => "Manager approved",
        LeaveEventKind.ManagerRejected => "Manager rejected",
        LeaveEventKind.HrApproved => "HR approved",
        LeaveEventKind.HrRejected => "HR rejected",
        LeaveEventKind.RouteConfigured => "Approval route saved",
        _ => kind.ToString()
    };
}
