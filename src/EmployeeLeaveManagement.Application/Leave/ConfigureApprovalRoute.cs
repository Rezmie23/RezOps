using EmployeeLeaveManagement.Domain.Leave;

namespace EmployeeLeaveManagement.Application.Leave;

public sealed record ConfigureApprovalRoute(Guid DepartmentId, Guid ManagerId, Guid HrId, Guid ActorUserId);
public sealed record DepartmentRouteDto(Guid Id, string Name, Guid? ManagerId, Guid? HrId);
public sealed record ApproverDto(Guid Id, string Name);
public sealed record ApprovalRouteOptions(IReadOnlyList<DepartmentRouteDto> Departments,
    IReadOnlyList<ApproverDto> Managers, IReadOnlyList<ApproverDto> HrAdministrators);

public interface IApprovalRoutes
{
    Task<ApprovalRouteOptions> GetOptionsAsync(CancellationToken cancellationToken);
    Task<LeaveResult> ConfigureAsync(ApprovalRoute route, Guid actorUserId, DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed class ConfigureApprovalRouteHandler(IApprovalRoutes routes, TimeProvider clock)
{
    public Task<LeaveResult> HandleAsync(ConfigureApprovalRoute command, CancellationToken cancellationToken)
    {
        if (command.DepartmentId == Guid.Empty || command.ManagerId == Guid.Empty
            || command.HrId == Guid.Empty || command.ManagerId == command.HrId)
        {
            return Task.FromResult(LeaveResult.Failure(LeaveError.Invalid, "Select a department and two different approvers."));
        }

        return routes.ConfigureAsync(new ApprovalRoute(command.DepartmentId, command.ManagerId, command.HrId),
            command.ActorUserId, clock.GetUtcNow(), cancellationToken);
    }
}
