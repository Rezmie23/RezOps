using EmployeeLeaveManagement.Application.Access;
using Microsoft.AspNetCore.Identity;

namespace EmployeeLeaveManagement.Infrastructure.Identity;

internal sealed class AccountSession(SignInManager<ApplicationUser> signInManager) : IAccountSession
{
    public async Task<SignInOutcome> SignInAsync(SignIn command)
    {
        var result = await signInManager.PasswordSignInAsync(
            command.Email, command.Password, command.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return SignInOutcome.Success;
        }

        return result.IsLockedOut ? SignInOutcome.LockedOut : SignInOutcome.InvalidCredentials;
    }

    public Task SignOutAsync() => signInManager.SignOutAsync();
}
