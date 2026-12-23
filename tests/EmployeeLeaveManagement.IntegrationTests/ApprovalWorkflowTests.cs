using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using EmployeeLeaveManagement.Application.Access;
using EmployeeLeaveManagement.Application.Leave;
using EmployeeLeaveManagement.Domain.Leave;
using EmployeeLeaveManagement.Domain.Organization;
using EmployeeLeaveManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EmployeeLeaveManagement.IntegrationTests;

public sealed class ApprovalWorkflowTests(SqlServerWebFixture fixture) : IClassFixture<SqlServerWebFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter<LeaveStatus>(),
            new JsonStringEnumConverter<ApprovalStage>(),
            new JsonStringEnumConverter<ApprovalTaskStatus>()
        }
    };

    [Fact]
    public async Task NotificationsFollowTheReviewAndAuditRecordsTheActor()
    {
        using var employee = await SignInAsync("employee", Roles.Employee);
        using var manager = await SignInAsync("manager", Roles.Manager);
        using var hr = await SignInAsync("hr", Roles.HrAdministrator);
        var day = FirstMonday(2050);
        var leave = await SubmitAsync(employee, day, day);
        var (managerTask, hrTask) = await GetTasksAsync(leave.Id);
        var managerInbox = await manager.GetStringAsync("/notifications");
        Assert.Contains($"Manager review requested for {leave.Reference}", managerInbox);
        Assert.DoesNotContain(leave.Reference, await hr.GetStringAsync("/notifications"));
        Assert.Contains($"Leave request {leave.Reference} submitted", await employee.GetStringAsync("/notifications"));

        Guid managerNotice;
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
            managerNotice = await database.LeaveNotifications.Where(entry => entry.TaskId == managerTask)
                .Select(entry => entry.Id).SingleAsync();
        }

        using var forbidden = await hr.PostAsync($"/notifications/{managerNotice}/open",
            Form(await hr.GetStringAsync("/notifications")));
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        using var marked = await manager.PostAsync($"/notifications/{managerNotice}/open", Form(managerInbox));
        Assert.Equal(HttpStatusCode.Redirect, marked.StatusCode);
        Assert.Equal($"/approvals/{managerTask}", marked.Headers.Location!.OriginalString);
        using var managerDecision = await DecideAsync(manager, managerTask, "approve", note: "Manager reviewed coverage");
        Assert.Equal(HttpStatusCode.Redirect, managerDecision.StatusCode);
        var hrInbox = await hr.GetStringAsync("/notifications");
        Assert.Contains($"HR review requested for {leave.Reference}", hrInbox);
        var hrNotice = await FindNoticeAsync(leave.Id, hrTask, "HR review");
        using var openedHr = await hr.PostAsync($"/notifications/{hrNotice}/open", Form(hrInbox));
        Assert.Equal($"/approvals/{hrTask}", openedHr.Headers.Location!.OriginalString);
        Assert.Contains("Manager reviewed coverage", await hr.GetStringAsync($"/approvals/{hrTask}"));
        using var finalDecision = await DecideAsync(hr, hrTask, "approve", note: "HR verified entitlement");
        Assert.Equal(HttpStatusCode.Redirect, finalDecision.StatusCode);
        var employeeInbox = await employee.GetStringAsync("/notifications");
        Assert.Contains($"Leave request {leave.Reference} approved", employeeInbox);
        var employeeNotice = await FindNoticeAsync(leave.Id, null, $"Leave request {leave.Reference} approved");
        using var openedEmployee = await employee.PostAsync($"/notifications/{employeeNotice}/open", Form(employeeInbox));
        Assert.Equal($"/leave/{leave.Id}", openedEmployee.Headers.Location!.OriginalString);
        var history = await employee.GetStringAsync($"/leave/{leave.Id}");
        Assert.Contains("Audit history", history);
        Assert.Contains("Manager approved", history);
        Assert.Contains("HR approved", history);
        Assert.Contains("Manager reviewed coverage", history);
        Assert.Contains("HR verified entitlement", history);
        Assert.Contains("HR verified entitlement", await manager.GetStringAsync($"/approvals/{managerTask}"));

        await using var readScope = fixture.Services.CreateAsyncScope();
        var persisted = readScope.ServiceProvider.GetRequiredService<FlowDbContext>();
        var events = await persisted.LeaveAuditEntries.Where(entry => entry.ApplicationId == leave.Id)
            .OrderBy(entry => entry.OccurredAt).ToListAsync();
        Assert.Equal(new[] { LeaveEventKind.Submitted, LeaveEventKind.ManagerApproved, LeaveEventKind.HrApproved },
            events.Select(entry => entry.Kind));
        Assert.Equal(3, events.Select(entry => entry.ActorUserId).Distinct().Count());
        var messages = await persisted.LeaveNotifications.Where(entry => entry.ApplicationId == leave.Id).ToListAsync();
        Assert.Equal(4, messages.Count);
        Assert.All(messages, entry => Assert.Equal(EmailDelivery.InboxOnly, entry.Delivery));
        Assert.NotNull(messages.Single(entry => entry.Id == managerNotice).ReadAt);
        Assert.NotNull(messages.Single(entry => entry.Id == hrNotice).ReadAt);
        Assert.NotNull(messages.Single(entry => entry.Id == employeeNotice).ReadAt);
    }

    private async Task<Guid> FindNoticeAsync(Guid applicationId, Guid? taskId, string subjectPrefix)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<FlowDbContext>().LeaveNotifications
            .Where(notice => notice.ApplicationId == applicationId && notice.TaskId == taskId
                && notice.Subject.StartsWith(subjectPrefix))
            .Select(notice => notice.Id).SingleAsync();
    }

    [Fact]
    public async Task FinalApprovalExportsOnceEvenAfterTransientFailureAndReplay()
    {
        using var employee = await SignInAsync("employee", Roles.Employee);
        using var manager = await SignInAsync("manager", Roles.Manager);
        using var hr = await SignInAsync("hr", Roles.HrAdministrator);
        var day = FirstMonday(2052);
        var leave = await SubmitAsync(employee, day, day);
        var (managerTask, hrTask) = await GetTasksAsync(leave.Id);
        using var managerDecision = await DecideAsync(manager, managerTask, "approve");
        Assert.Equal(HttpStatusCode.Redirect, managerDecision.StatusCode);

        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
        Assert.False(await database.ErpOutboxMessages.AnyAsync(message => message.ApplicationId == leave.Id));
        using var managerExports = await manager.GetAsync("/erp-exports");
        Assert.Equal("/account/denied", managerExports.Headers.Location!.AbsolutePath);
        using var finalDecision = await DecideAsync(hr, hrTask, "approve", note: "Private decision context");
        Assert.Equal(HttpStatusCode.Redirect, finalDecision.StatusCode);
        var message = await database.ErpOutboxMessages.AsNoTracking().SingleAsync(item => item.ApplicationId == leave.Id);
        Assert.Equal(ErpExportStatus.Pending, message.Status);
        var payload = JsonSerializer.Deserialize<ErpLeavePayload>(message.Payload, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("DEV-001", payload.EmployeeNumber);
        Assert.Equal(leave.Reference, payload.Reference);
        Assert.Equal(1, payload.WorkingDays);
        Assert.DoesNotContain("Approval workflow test", message.Payload);
        Assert.DoesNotContain("Private decision context", message.Payload);

        using var worker = fixture.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ErpExport:Enabled"] = "true",
                ["ErpExport:SimulateFailures"] = "1"
            })));
        _ = worker.Services;
        var delivered = await WaitForDeliveryAsync(database, message.Id, 2);
        Assert.StartsWith("SAP-MOCK-", delivered.Receipt);
        Assert.Equal(2, delivered.Attempts);

        // Replay the same message to model a receiver commit whose acknowledgment the publisher lost.
        await database.ErpOutboxMessages.Where(item => item.Id == message.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(item => item.Status, ErpExportStatus.Pending)
            .SetProperty(item => item.NextAttemptAt, DateTimeOffset.UtcNow));
        var replay = await WaitForDeliveryAsync(database, message.Id, 3);
        Assert.Equal(delivered.Receipt, replay.Receipt);
        Assert.Equal(1, await database.MockErpReceipts.CountAsync(receipt => receipt.MessageId == message.Id));
        Assert.Contains(delivered.Receipt!, await hr.GetStringAsync("/erp-exports"));
    }

    private static async Task<ErpOutboxMessage> WaitForDeliveryAsync(FlowDbContext database, Guid id, int attempts)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            var message = await database.ErpOutboxMessages.AsNoTracking().SingleAsync(item => item.Id == id, timeout.Token);
            if (message.Status == ErpExportStatus.Delivered && message.Attempts >= attempts)
            {
                return message;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), timeout.Token);
        }
    }

    [Fact]
    public async Task ManagerActivatesHrAndOnlyFinalApprovalChargesBothYears()
    {
        using var employee = await SignInAsync("employee", Roles.Employee);
        using var manager = await SignInAsync("manager", Roles.Manager);
        using var hr = await SignInAsync("hr", Roles.HrAdministrator);
        var leave = await SubmitAsync(employee, new(2040, 12, 28), new(2041, 1, 4));
        var (managerTask, hrTask) = await GetTasksAsync(leave.Id);
        Assert.Contains(leave.Reference, await manager.GetStringAsync("/approvals"));
        Assert.DoesNotContain(leave.Reference, await hr.GetStringAsync("/approvals"));
        using var hidden = await hr.GetAsync($"/approvals/{hrTask}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var wrongTask = await manager.GetAsync($"/approvals/{hrTask}");
        Assert.Equal(HttpStatusCode.NotFound, wrongTask.StatusCode);
        using var earlyDecision = await DecideAsync(hr, hrTask, "approve", "/approvals");
        Assert.Equal(HttpStatusCode.NotFound, earlyDecision.StatusCode);

        using var managerDecision = await DecideAsync(manager, managerTask, "approve");
        Assert.Equal(HttpStatusCode.Redirect, managerDecision.StatusCode);
        var afterManager = await DetailsAsync(employee, leave.Id);
        Assert.Equal(LeaveStatus.PendingApproval, afterManager.Status);
        Assert.Equal(ApprovalTaskStatus.Pending, afterManager.ApprovalProgress.Single(step => step.Stage == ApprovalStage.Hr).Status);
        Assert.Equal(0, (await AnnualAsync(employee, 2040)).UsedDays);
        Assert.Equal(0, (await AnnualAsync(employee, 2041)).UsedDays);
        Assert.Contains(leave.Reference, await hr.GetStringAsync("/approvals"));
        using var duplicateManager = await DecideAsync(manager, managerTask, "approve");
        Assert.Equal(HttpStatusCode.Conflict, duplicateManager.StatusCode);

        // Two final decisions racing against the same task may post the reservation only once.
        using var otherHrSession = await SignInAsync("hr", Roles.HrAdministrator);
        var decisions = await Task.WhenAll(DecideAsync(hr, hrTask, "approve"), DecideAsync(otherHrSession, hrTask, "approve"));
        using var first = decisions[0];
        using var second = decisions[1];
        Assert.Single(decisions, response => response.StatusCode == HttpStatusCode.Redirect);
        Assert.Single(decisions, response => response.StatusCode == HttpStatusCode.Conflict);
        var finalized = await DetailsAsync(employee, leave.Id);
        Assert.Equal(LeaveStatus.Approved, finalized.Status);
        Assert.All(finalized.ApprovalProgress, step => Assert.Equal(ApprovalTaskStatus.Approved, step.Status));
        var firstYear = await AnnualAsync(employee, 2040);
        var secondYear = await AnnualAsync(employee, 2041);
        Assert.True(firstYear.UsedDays > 0 && secondYear.UsedDays > 0);
        Assert.Equal(leave.Days, firstYear.UsedDays + secondYear.UsedDays);
        Assert.Equal(0, firstYear.PendingDays + secondYear.PendingDays);
        using var approvedCancellation = await CancelAsync(employee, leave.Id);
        Assert.Equal(HttpStatusCode.Conflict, approvedCancellation.StatusCode);
    }

    [Theory]
    [InlineData(false, 2042)]
    [InlineData(true, 2043)]
    public async Task RejectionAtEitherStageReleasesTheReservation(bool atHr, int year)
    {
        using var employee = await SignInAsync("employee", Roles.Employee);
        using var manager = await SignInAsync("manager", Roles.Manager);
        using var hr = await SignInAsync("hr", Roles.HrAdministrator);
        var date = FirstMonday(year);
        var leave = await SubmitAsync(employee, date, date);
        var (managerTask, hrTask) = await GetTasksAsync(leave.Id);

        if (atHr)
        {
            using var managerDecision = await DecideAsync(manager, managerTask, "approve");
            Assert.Equal(HttpStatusCode.Redirect, managerDecision.StatusCode);
        }

        using var rejection = await DecideAsync(atHr ? hr : manager, atHr ? hrTask : managerTask, "reject");
        Assert.Equal(HttpStatusCode.Redirect, rejection.StatusCode);
        var finalized = await DetailsAsync(employee, leave.Id);
        Assert.Equal(LeaveStatus.Rejected, finalized.Status);
        Assert.Contains(finalized.ApprovalProgress, step => step.Status == ApprovalTaskStatus.Rejected &&
            step.Note == "Workflow verification");
        var balance = await AnnualAsync(employee, year);
        Assert.Equal(0, balance.UsedDays);
        Assert.Equal(0, balance.PendingDays);
        Assert.Equal(balance.Entitlement, balance.AvailableDays);
        Assert.DoesNotContain(leave.Reference, await hr.GetStringAsync("/approvals"));
    }

    [Fact]
    public async Task EmployeeCancellationAfterManagerReviewClosesHrTask()
    {
        using var employee = await SignInAsync("employee", Roles.Employee);
        using var manager = await SignInAsync("manager", Roles.Manager);
        using var hr = await SignInAsync("hr", Roles.HrAdministrator);
        var date = FirstMonday(2044);
        var leave = await SubmitAsync(employee, date, date);
        var (managerTask, hrTask) = await GetTasksAsync(leave.Id);
        using var managerDecision = await DecideAsync(manager, managerTask, "approve");
        Assert.Equal(HttpStatusCode.Redirect, managerDecision.StatusCode);
        using var cancelled = await CancelAsync(employee, leave.Id);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        using var lateDecision = await DecideAsync(hr, hrTask, "approve");
        Assert.Equal(HttpStatusCode.Conflict, lateDecision.StatusCode);
        Assert.Equal(0, (await AnnualAsync(employee, 2044)).UsedDays);
        var details = await DetailsAsync(employee, leave.Id);
        Assert.Equal(LeaveStatus.Cancelled, details.Status);
        Assert.Equal(ApprovalTaskStatus.Closed, details.ApprovalProgress.Single(step => step.Stage == ApprovalStage.Hr).Status);
    }

    [Fact]
    public async Task HrCanConfigureADepartmentAndRoutePreviouslyUnassignedApplications()
    {
        using var employee = await SignInAsync("employee", Roles.Employee);
        using var manager = await SignInAsync("manager", Roles.Manager);
        using var hr = await SignInAsync("hr", Roles.HrAdministrator);
        using var employeeQueue = await employee.GetAsync("/approvals");
        using var managerConfig = await manager.GetAsync("/approval-routes");
        Assert.Equal("/account/denied", employeeQueue.Headers.Location!.AbsolutePath);
        Assert.Equal("/account/denied", managerConfig.Headers.Location!.AbsolutePath);

        Guid managerId;
        Guid hrId;
        Guid departmentId;
        Guid legacyId;
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FlowDbContext>();
            var development = await database.ApprovalRoutes.SingleAsync(route => route.DepartmentId ==
                database.Departments.Where(department => department.Code == "DEV").Select(department => department.Id).Single());
            managerId = development.ManagerId;
            hrId = development.HrId;
            var department = new Department("TEST-LEGACY", "Legacy department");
            // A test account with no role can be linked to an imported employee record.
            var userId = await database.Users.Where(user => user.UserName == "unassigned@flowerp.example")
                .Select(user => user.Id).SingleAsync();
            var legacyEmployee = new Employee(userId, "TEST-LEGACY", "Legacy employee", department.Id);
            var annualId = await database.LeaveTypes.Where(type => type.Code == "ANNUAL").Select(type => type.Id).SingleAsync();
            var date = FirstMonday(2045);
            var pending = new LeaveApplication(legacyEmployee.Id, annualId, date, date, "Imported application",
                new Dictionary<int, int> { [2045] = 1 }, DateTimeOffset.UtcNow);
            database.AddRange(department, legacyEmployee, pending, new LeaveBalance(legacyEmployee.Id, annualId, 2045, 14));
            await database.SaveChangesAsync();
            departmentId = department.Id;
            legacyId = pending.Id;
        }

        var config = await hr.GetStringAsync("/approval-routes");
        Assert.Contains("Legacy department", config);
        using var invalid = await hr.PostAsync("/approval-routes", Form(config,
            new("departmentId", departmentId.ToString()), new("managerId", hrId.ToString()), new("hrId", managerId.ToString())));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var saved = await hr.PostAsync("/approval-routes", Form(config,
            new("departmentId", departmentId.ToString()), new("managerId", managerId.ToString()), new("hrId", hrId.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var (managerTask, hrTask) = await GetTasksAsync(legacyId);
        Assert.Contains($"/approvals/{managerTask}", await manager.GetStringAsync("/approvals"));
        Assert.DoesNotContain($"/approvals/{hrTask}", await hr.GetStringAsync("/approvals"));
    }

    private async Task<(Guid Manager, Guid Hr)> GetTasksAsync(Guid applicationId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var tasks = await scope.ServiceProvider.GetRequiredService<FlowDbContext>().ApprovalTasks
            .Where(task => task.ApplicationId == applicationId).ToDictionaryAsync(task => task.Stage, task => task.Id);
        return (tasks[ApprovalStage.Manager], tasks[ApprovalStage.Hr]);
    }

    private async Task<HttpClient> SignInAsync(string account, string role)
    {
        var client = fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.GetStringAsync("/account/login");
        using var response = await client.PostAsync("/account/login", Form(login,
            new("Email", $"{account}@flowerp.example"), new("Password", fixture.PasswordFor(role))));
        Assert.Equal("/workspace", response.Headers.Location!.OriginalString);
        if (role == Roles.Employee)
        {
            var token = await client.GetFromJsonAsync<EmployeeLeaveManagement.Web.Features.Leave.LeaveFormToken>("/api/leave/antiforgery");
            client.DefaultRequestHeaders.Add(token!.HeaderName, token.RequestToken);
        }
        return client;
    }

    private static async Task<LeaveDetailsDto> SubmitAsync(HttpClient employee, DateOnly start, DateOnly end)
    {
        var types = (await employee.GetFromJsonAsync<LeaveTypeDto[]>("/api/leave/types"))!;
        using var response = await employee.PostAsJsonAsync("/api/leave/applications",
            new { LeaveTypeId = types.Single(type => type.Code == "ANNUAL").Id, StartDate = start, EndDate = end, Reason = "Approval workflow test" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LeaveDetailsDto>(JsonOptions))!;
    }

    private static async Task<HttpResponseMessage> DecideAsync(HttpClient reviewer, Guid taskId, string decision,
        string? tokenPage = null, string note = "Workflow verification")
    {
        var form = await reviewer.GetStringAsync(tokenPage ?? $"/approvals/{taskId}");
        return await reviewer.PostAsync($"/approvals/{taskId}/decision", Form(form,
            new("Decision", decision), new("Note", note)));
    }

    private static Task<HttpResponseMessage> CancelAsync(HttpClient employee, Guid id) =>
        employee.PostAsync($"/api/leave/applications/{id}/cancel", null);

    private static async Task<LeaveDetailsDto> DetailsAsync(HttpClient employee, Guid id) =>
        (await employee.GetFromJsonAsync<LeaveDetailsDto>($"/api/leave/applications/{id}", JsonOptions))!;

    private static async Task<LeaveBalanceDto> AnnualAsync(HttpClient employee, int year) =>
        (await employee.GetFromJsonAsync<LeaveBalanceDto[]>($"/api/leave/balances?year={year}"))!
            .Single(balance => balance.LeaveType == "Annual Leave");

    private static DateOnly FirstMonday(int year)
    {
        var start = new DateOnly(year, 1, 1);
        return start.AddDays(((int)DayOfWeek.Monday - (int)start.DayOfWeek + 7) % 7);
    }

    private static FormUrlEncodedContent Form(string page, params KeyValuePair<string, string>[] fields)
    {
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        return new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", token.Groups[1].Value)]);
    }
}
