using EmployeeLeaveManagement.Application.Leave;

namespace EmployeeLeaveManagement.Application.Employees;

public sealed record WorkspaceDashboard(EmployeeProfile Profile, int Year, int? AnnualAvailable, int PendingRequests,
    int ApprovalCount, int UnreadCount, int? Headcount, int? ExportsPending, int? ExportsFailed,
    IReadOnlyList<LeaveSummaryDto> RecentApplications, IReadOnlyList<ApprovalQueueItem> RecentApprovals);

public interface IWorkspaceQueries
{
    Task<WorkspaceDashboard> GetAsync(EmployeeProfile profile, Guid userId, int year, bool employee,
        bool manager, bool hr, CancellationToken cancellationToken);
}
