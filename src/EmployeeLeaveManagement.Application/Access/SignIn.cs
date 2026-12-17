namespace EmployeeLeaveManagement.Application.Access;

public sealed record SignIn(string Email, string Password, bool RememberMe);

public enum SignInOutcome
{
    Success,
    InvalidCredentials,
    LockedOut
}

public interface IAccountSession
{
    Task<SignInOutcome> SignInAsync(SignIn command);
    Task SignOutAsync();
}
