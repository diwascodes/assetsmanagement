using Iats.Modules.Identity.Api.ViewModels;
using Iats.Modules.Identity.Application;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Identity.Api.Controllers;

[Route("Account")]
public sealed class AccountController(IIdentityService identityService) : Controller
{
    [HttpGet("Login")]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel());

    [HttpPost("Login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await identityService.LoginAsync(new LoginRequest(model.Email, model.Password));
        if (!result.Succeeded)
        {
            model.ErrorMessage = result.Reason;
            ModelState.AddModelError(string.Empty, result.Reason ?? "Login failed.");
            return View(model);
        }

        return LocalRedirect(returnUrl ?? "/Assets");
    }

    [HttpGet("Register")]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost("Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await identityService.RegisterUserAsync(new RegisterRequest(model.Email, model.Password));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Reason ?? "Registration failed.");
            return View(model);
        }

        return RedirectToAction(nameof(Login));
    }

    [HttpPost("Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await identityService.LogoutAsync();
        return LocalRedirect("/");
    }

    [HttpGet("AccessDenied")]
    public IActionResult AccessDenied() => View();

    #region
    public async Task<IActionResult> RoleManagement()
    {
        return View();
    }
    #endregion
}
