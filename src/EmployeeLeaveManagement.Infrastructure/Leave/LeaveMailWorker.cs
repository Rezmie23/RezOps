using System.Net;
using System.Net.Mail;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed class LeaveMailWorker(IServiceScopeFactory scopes, IOptions<LeaveMailOptions> options,
    TimeProvider clock, ILogger<LeaveMailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), clock);
        do
        {
            try
            {
                await SendDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning("Leave email queue could not be processed ({ErrorType}).", exception.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SendDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        var now = clock.GetUtcNow();
        var ids = await database.LeaveNotifications.Where(notice => notice.Delivery == EmailDelivery.Queued
                && notice.NextAttemptAt <= now)
            .OrderBy(notice => notice.NextAttemptAt).ThenBy(notice => notice.Id)
            .Select(notice => notice.Id).Take(20).ToListAsync(cancellationToken);

        foreach (var id in ids)
        {
            await SendAsync(database, id, cancellationToken);
        }
    }

    private async Task SendAsync(FlowDbContext database, Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var resource = $"LeaveEmail:{id:N}";
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 1000;
            IF @result < 0 THROW 51003, 'Leave email lock unavailable.', 1;
            """, cancellationToken);

        var now = clock.GetUtcNow();
        var notice = await database.LeaveNotifications.SingleOrDefaultAsync(entry => entry.Id == id
            && entry.Delivery == EmailDelivery.Queued && entry.NextAttemptAt <= now, cancellationToken);
        if (notice is null)
        {
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var settings = options.Value;
            using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.UseTls };
            if (!string.IsNullOrEmpty(settings.UserName))
            {
                client.Credentials = new NetworkCredential(settings.UserName, settings.Password);
            }

            using var message = new MailMessage(settings.From, notice.RecipientAddress!, notice.Subject, notice.Body);
            await client.SendMailAsync(message, timeout.Token);
            notice.MarkSent(clock.GetUtcNow());
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested
            && exception is SmtpException or OperationCanceledException or FormatException)
        {
            notice.MarkDeliveryFailure(clock.GetUtcNow());
            logger.LogWarning("Leave notification {NotificationId} email attempt failed ({ErrorType}).",
                id, exception.GetType().Name);
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
