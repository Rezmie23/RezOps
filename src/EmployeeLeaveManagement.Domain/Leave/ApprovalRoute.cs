namespace EmployeeLeaveManagement.Domain.Leave;

public sealed class ApprovalRoute
{
    private ApprovalRoute() { }

    public ApprovalRoute(Guid departmentId, Guid managerId, Guid hrId)
    {
        DepartmentId = departmentId;
        Assign(managerId, hrId);
    }

    public Guid DepartmentId { get; private set; }
    public Guid ManagerId { get; private set; }
    public Guid HrId { get; private set; }

    public void Assign(Guid managerId, Guid hrId)
    {
        if (managerId == Guid.Empty || hrId == Guid.Empty || managerId == hrId)
        {
            throw new ArgumentException("Assign two different approvers.");
        }

        ManagerId = managerId;
        HrId = hrId;
    }
}
