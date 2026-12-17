using EmployeeLeaveManagement.Application.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeLeaveManagement.Web.Features.Account;

[Route("account")]
public sealed class AccountController(IAccountSession session) : Controller
{
    [HttpGet("login"), AllowAnonymous]
    public IActionResult Login(string? returnUrl) =>
        View(new LoginInput { ReturnUrl = returnUrl });

    [HttpPost("login"), AllowAnonymous]
    public async Task<IActionResult> Login(LoginInput input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var outcome = await session.SignInAsync(new SignIn(input.Email, input.Password, input.RememberMe));
        if (outcome == SignInOutcome.Success)
        {
            return Url.IsLocalUrl(input.ReturnUrl)
                ? LocalRedirect(input.ReturnUrl)
                : RedirectToAction("Index", "Workspace");
        }

        ModelState.AddModelError("", outcome == SignInOutcome.LockedOut
            ? "Sign-in is temporarily locked. Try again later."
            : "The email or password is incorrect.");
        return View(input);
    }

    [HttpPost("logout"), Authorize]
    public async Task<IActionResult> Logout()
    {
        await session.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet("denied"), AllowAnonymous]
    public IActionResult Denied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
