using System.Text.Json;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed class SqlErpExports(FlowDbContext database) : IErpExports
{
    internal static JsonSerializerOptions PayloadOptions { get; } = new(JsonSerializerDefaults.Web);

    public async Task EnqueueAsync(LeaveApplication application, DateTimeOffset approvedAt, CancellationToken cancellationToken)
    {
        var employeeNumber = await database.Employees.Where(employee => employee.Id == application.EmployeeId)
            .Select(employee => employee.Number).SingleAsync(cancellationToken);
        var leaveType = await database.LeaveTypes.Where(type => type.Id == application.LeaveTypeId)
            .Select(type => type.Code).SingleAsync(cancellationToken);
        var payload = new ErpLeavePayload(1, application.Reference, employeeNumber, leaveType,
            application.StartDate, application.EndDate, application.Days,
            application.Allocations.OrderBy(item => item.Year)
                .Select(item => new ErpLeaveAllocation(item.Year, item.Days)).ToList(),
            approvedAt);
        database.ErpOutboxMessages.Add(new ErpOutboxMessage(application.Id, application.Reference,
            JsonSerializer.Serialize(payload, PayloadOptions), approvedAt));
    }

    public async Task<IReadOnlyList<ErpExportItem>> GetRecentAsync(CancellationToken cancellationToken) =>
        await database.ErpOutboxMessages.OrderByDescending(message => message.CreatedAt).ThenBy(message => message.Id)
            .Take(100)
            .Select(message => new ErpExportItem(message.Id, message.ApplicationReference, message.Status, message.Attempts,
                message.CreatedAt, message.NextAttemptAt, message.DeliveredAt, message.Receipt, message.LastError))
            .ToListAsync(cancellationToken);

    public async Task<bool> RetryAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        await database.ErpOutboxMessages.Where(message => message.Id == id && message.Status == ErpExportStatus.Failed)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(message => message.Status, ErpExportStatus.Pending)
                .SetProperty(message => message.Attempts, 0)
                .SetProperty(message => message.NextAttemptAt, now), cancellationToken) > 0;
}
