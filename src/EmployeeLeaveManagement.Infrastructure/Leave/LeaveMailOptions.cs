namespace EmployeeLeaveManagement.Infrastructure.Leave;

internal sealed class LeaveMailOptions
{
    public bool Enabled { get; init; }
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 587;
    public bool UseTls { get; init; } = true;
    public string From { get; init; } = string.Empty;
    public string? UserName { get; init; }
    public string? Password { get; init; }
}
