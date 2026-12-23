using System.Net.Mail;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed class SqlLeaveActivity(FlowDbContext database, IOptions<LeaveMailOptions> mail)
    : ILeaveActivityStore, ILeaveActivityQueries
{
    public async Task WriteAuditAsync(Guid actorUserId, Guid? applicationId, Guid? departmentId, LeaveEventKind kind,
        DateTimeOffset occurredAt, string? detail, CancellationToken cancellationToken)
    {
        var actorName = await database.Employees.Where(employee => employee.UserId == actorUserId)
            .Select(employee => employee.FullName).SingleOrDefaultAsync(cancellationToken);
        database.LeaveAuditEntries.Add(new LeaveAuditEntry(applicationId, departmentId, actorUserId,
            actorName ?? "Account", kind, occurredAt, detail));
    }

    public async Task WriteNotificationAsync(LeaveMessage message, CancellationToken cancellationToken)
    {
        var recipient = await (
            from employee in database.Employees
            join user in database.Users on employee.UserId equals user.Id
            where employee.Id == message.EmployeeId
            select new { user.Id, user.Email, user.EmailConfirmed }
        ).SingleAsync(cancellationToken);
        var deliver = mail.Value.Enabled && recipient.EmailConfirmed && MailAddress.TryCreate(recipient.Email, out _);
        database.LeaveNotifications.Add(new LeaveNotification(recipient.Id, recipient.Email, message.ApplicationId,
            message.TaskId, message.Subject, message.Body, message.CreatedAt,
            deliver ? EmailDelivery.Queued : EmailDelivery.InboxOnly));
    }

    public async Task<IReadOnlyList<AuditItem>> GetApplicationHistoryAsync(Guid applicationId,
        CancellationToken cancellationToken) =>
        await database.LeaveAuditEntries.Where(entry => entry.ApplicationId == applicationId)
            .OrderBy(entry => entry.OccurredAt).ThenBy(entry => entry.Id)
            .Select(entry => new AuditItem(entry.Kind, entry.ActorName, entry.OccurredAt, entry.Detail))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AuditItem>> GetRouteHistoryAsync(CancellationToken cancellationToken) =>
        await database.LeaveAuditEntries.Where(entry => entry.Kind == LeaveEventKind.RouteConfigured)
            .OrderByDescending(entry => entry.OccurredAt).ThenBy(entry => entry.Id).Take(20)
            .Select(entry => new AuditItem(entry.Kind, entry.ActorName, entry.OccurredAt, entry.Detail))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationItem>> GetInboxAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.LeaveNotifications.Where(notice => notice.RecipientUserId == userId)
            .OrderByDescending(notice => notice.CreatedAt).ThenBy(notice => notice.Id).Take(50)
            .Select(notice => new NotificationItem(notice.Id, notice.ApplicationId, notice.TaskId, notice.Subject,
                notice.Body, notice.CreatedAt, notice.ReadAt, notice.Delivery))
            .ToListAsync(cancellationToken);

    public async Task<bool> MarkReadAsync(Guid userId, Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        await database.LeaveNotifications.Where(notice => notice.Id == id && notice.RecipientUserId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(notice => notice.ReadAt, notice => notice.ReadAt ?? now),
                cancellationToken) > 0;

    public async Task<NotificationTarget?> OpenNotificationAsync(Guid userId, Guid id, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var target = await database.LeaveNotifications.Where(notice => notice.RecipientUserId == userId && notice.Id == id)
            .Select(notice => new NotificationTarget(notice.ApplicationId, notice.TaskId)).SingleOrDefaultAsync(cancellationToken);
        if (target is not null)
        {
            await MarkReadAsync(userId, id, now, cancellationToken);
        }

        return target;
    }
}
