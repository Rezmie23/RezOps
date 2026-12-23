using System.Text.Json;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed class ErpOutboxWorker(IServiceScopeFactory scopes, IErpGateway gateway, IOptions<ErpWorkerOptions> options,
    TimeProvider clock, ILogger<ErpOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2), clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await DispatchDueAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("ERP outbox polling failed ({ErrorType}).", exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task DispatchDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        var now = clock.GetUtcNow();
        var due = await database.ErpOutboxMessages.Where(message => message.Status == ErpExportStatus.Pending
                && message.NextAttemptAt <= now)
            .OrderBy(message => message.NextAttemptAt).ThenBy(message => message.Id)
            .Select(message => message.Id).Take(20).ToListAsync(cancellationToken);

        foreach (var id in due)
        {
            await DispatchAsync(id, cancellationToken);
        }
    }

    private async Task DispatchAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var resource = $"ErpOutbox:{id:N}";
        try
        {
            await database.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = 0;
                IF @result = -1 THROW 51004, 'ERP export already claimed.', 1;
                IF @result < 0 THROW 51005, 'ERP export lock failed.', 1;
                """, cancellationToken);
        }
        catch (SqlException exception) when (exception.Number == 51004)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var message = await database.ErpOutboxMessages.SingleOrDefaultAsync(entry => entry.Id == id
            && entry.Status == ErpExportStatus.Pending && entry.NextAttemptAt <= now, cancellationToken);
        if (message is null)
        {
            return;
        }

        try
        {
            var payload = JsonSerializer.Deserialize<ErpLeavePayload>(message.Payload, SqlErpExports.PayloadOptions);
            if (payload is not { SchemaVersion: 1 })
            {
                throw new JsonException("Unknown leave export payload version.");
            }

            var receipt = await gateway.DeliverAsync(id, payload, message.Payload, message.Attempts + 1, cancellationToken);
            message.Deliver(receipt, clock.GetUtcNow());
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            message.RecordFailure(exception is JsonException ? "Unsupported export payload" : "ERP delivery unavailable",
                clock.GetUtcNow());
            logger.LogWarning("ERP export {MessageId} attempt failed ({ErrorType}).", id, exception.GetType().Name);
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
