using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed class ErpWorkerOptions
{
    public bool Enabled { get; init; } = true;
    public int SimulateFailures { get; init; }
}

internal interface IErpGateway
{
    Task<string> DeliverAsync(Guid messageId, ErpLeavePayload payload, string serializedPayload, int attempt,
        CancellationToken cancellationToken);
}

internal sealed class MockErpGateway(IServiceScopeFactory scopes, IOptions<ErpWorkerOptions> options, TimeProvider clock)
    : IErpGateway
{
    public async Task<string> DeliverAsync(Guid messageId, ErpLeavePayload payload, string serializedPayload, int attempt,
        CancellationToken cancellationToken)
    {
        if (attempt <= options.Value.SimulateFailures)
        {
            throw new InvalidOperationException("Simulated ERP unavailability.");
        }

        // The mock commits independently of the publisher, as a receiver would.
        await using var scope = scopes.CreateAsyncScope();
        var receiver = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        var receipt = $"SAP-MOCK-{messageId:N}".ToUpperInvariant();
        var receivedAt = clock.GetUtcNow();
        await receiver.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO dbo.MockErpReceipts (MessageId, ApplicationReference, Receipt, Payload, ReceivedAt)
            SELECT {messageId}, {payload.Reference}, {receipt}, {serializedPayload}, {receivedAt}
            WHERE NOT EXISTS (
                SELECT 1 FROM dbo.MockErpReceipts WITH (UPDLOCK, HOLDLOCK) WHERE MessageId = {messageId}
            );
            """, cancellationToken);

        var existing = await receiver.MockErpReceipts.SingleAsync(row => row.MessageId == messageId, cancellationToken);
        if (!string.Equals(existing.Payload, serializedPayload, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("ERP message ID was reused with a different payload.");
        }

        return existing.Receipt;
    }
}

public sealed class MockErpReceipt
{
    public Guid MessageId { get; private set; }
    public string ApplicationReference { get; private set; } = null!;
    public string Receipt { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTimeOffset ReceivedAt { get; private set; }
}
