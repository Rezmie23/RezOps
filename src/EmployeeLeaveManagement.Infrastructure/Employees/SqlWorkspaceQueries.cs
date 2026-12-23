using EmployeeLeaveManagement.Application.Employees;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Employees;

internal sealed class SqlWorkspaceQueries(FlowDbContext database, ILeaveQueries leave, IApprovalQueries approvals)
    : IWorkspaceQueries
{
    public async Task<WorkspaceDashboard> GetAsync(EmployeeProfile profile, Guid userId, int year, bool employee,
        bool manager, bool hr, CancellationToken cancellationToken)
    {
        int? annualAvailable = null;
        var pendingRequests = 0;
        IReadOnlyList<LeaveSummaryDto> recent = [];
        if (employee)
        {
            var applications = database.LeaveApplications.Where(entry => entry.Employee.UserId == userId);
            pendingRequests = await applications.CountAsync(entry => entry.Status == LeaveStatus.PendingApproval, cancellationToken);
            recent = await applications.OrderByDescending(entry => entry.SubmittedAt).ThenBy(entry => entry.Id).Take(4)
                .Select(entry => new LeaveSummaryDto(entry.Id, entry.Reference, entry.LeaveType.Name,
                    entry.StartDate, entry.EndDate, entry.Days, entry.Status, entry.SubmittedAt))
                .ToListAsync(cancellationToken);
            var annualTypeId = await database.LeaveTypes.Where(type => type.Code == "ANNUAL")
                .Select(type => (int?)type.Id).SingleOrDefaultAsync(cancellationToken);
            var balances = await leave.GetBalancesAsync(userId, year, cancellationToken);
            annualAvailable = balances?.SingleOrDefault(balance => balance.LeaveTypeId == annualTypeId)?.AvailableDays;
        }

        IReadOnlyList<ApprovalQueueItem> queue = manager || hr
            ? await approvals.GetQueueAsync(new ApprovalReviewer(userId, manager, hr), cancellationToken)
            : [];
        var unread = await database.LeaveNotifications.CountAsync(notice => notice.RecipientUserId == userId
            && notice.ReadAt == null, cancellationToken);
        int? headcount = hr ? await database.Employees.CountAsync(cancellationToken) : null;
        var exports = hr
            ? await database.ErpOutboxMessages.GroupBy(message => message.Status)
                .Select(group => new { Status = group.Key, Count = group.Count() })
                .ToDictionaryAsync(group => group.Status, group => group.Count, cancellationToken)
            : null;
        return new WorkspaceDashboard(profile, year, annualAvailable, pendingRequests, queue.Count, unread, headcount,
            exports?.GetValueOrDefault(ErpExportStatus.Pending), exports?.GetValueOrDefault(ErpExportStatus.Failed),
            recent, queue.Take(4).ToArray());
    }
}
