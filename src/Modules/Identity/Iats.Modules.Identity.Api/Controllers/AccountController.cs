using Iats.Modules.Identity.Api.Filters;
using Iats.Modules.Identity.Api.ViewModels;
using Iats.Modules.Identity.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Identity.Api.Controllers;

[Route("Account")]
public sealed class AccountController(IIdentityService identityService) : Controller
{
    [HttpGet("Login")]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost("Login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(model);

        var result = await identityService.LoginAsync(new LoginRequest(model.Email, model.Password));
        if (!result.Succeeded)
        {
            model.ErrorMessage = result.Reason;
            ModelState.AddModelError(string.Empty, result.Reason ?? "Login failed.");
            return View(model);
        }

        return LocalRedirect(returnUrl ?? "/");
    }

    [HttpGet("Register")]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost("Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (model.ConfirmPassword is not null
            && !string.Equals(model.Password, model.ConfirmPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(model.ConfirmPassword), "Passwords do not match.");
        }

        if (!ModelState.IsValid)
            return View(model);

        var result = await identityService.RegisterUserAsync(new RegisterRequest(model.Email, model.Password));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Reason ?? "Registration failed.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Account created successfully. Please sign in.";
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

    #region Roles
    [HttpGet("Roles")]
    [RequireIdentityAccess]
    public async Task<IActionResult> RoleManagement(Guid? editId = null, CancellationToken cancellationToken = default)
    {
        var roles = await identityService.GetRolesAsync(cancellationToken);
        string? editRoleName = null;

        if (editId.HasValue)
        {
            var roleResult = await identityService.GetRoleByIdAsync(editId.Value, cancellationToken);
            if (roleResult.IsSuccess)
                editRoleName = roleResult.Value.Name;
            else
                TempData["ErrorMessage"] = roleResult.Error.Message;
        }

        return View(new RoleManagementViewModel
        {
            Roles = roles,
            EditRoleId = editRoleName is not null ? editId : null,
            EditRoleName = editRoleName,
        });
    }

    [HttpPost("Roles/Create")]
    [RequireIdentityAccess]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRole(string newRoleName, CancellationToken cancellationToken = default)
    {
        var result = await identityService.CreateRoleAsync(newRoleName, cancellationToken);
        if (result.IsSuccess)
            TempData["SuccessMessage"] = $"Role '{result.Value.Name}' created.";
        else
            TempData["ErrorMessage"] = result.Error.Message;

        return RedirectToAction(nameof(RoleManagement));
    }

    [HttpPost("Roles/Update")]
    [RequireIdentityAccess]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateRole(Guid editRoleId, string editRoleName, CancellationToken cancellationToken = default)
    {
        var result = await identityService.UpdateRoleAsync(editRoleId, editRoleName, cancellationToken);
        if (result.IsSuccess)
        {
            TempData["SuccessMessage"] = $"Role '{result.Value.Name}' updated.";
            return RedirectToAction(nameof(RoleManagement));
        }

        TempData["ErrorMessage"] = result.Error.Message;
        return RedirectToAction(nameof(RoleManagement), new { editId = editRoleId });
    }

    [HttpPost("Roles/Delete/{id:guid}")]
    [RequireIdentityAccess]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRole(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await identityService.DeleteRoleAsync(id, cancellationToken);
        if (result.IsSuccess)
            TempData["SuccessMessage"] = "Role deleted.";
        else
            TempData["ErrorMessage"] = result.Error.Message;

        return RedirectToAction(nameof(RoleManagement));
    }
    #endregion

    #region User Roles
    [HttpGet("Users")]
    [RequireIdentityAccess]
    public async Task<IActionResult> UserManagement(CancellationToken cancellationToken = default)
    {
        var users = await identityService.GetUsersWithRolesAsync(cancellationToken);
        var roles = await identityService.GetRolesAsync(cancellationToken);

        return View(new UserManagementViewModel
        {
            Users = users,
            AvailableRoles = roles,
        });
    }

    [HttpPost("Users/AssignRoles")]
    [RequireIdentityAccess]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateUserRoles(
        Guid userId,
        [FromForm] List<string>? roles,
        CancellationToken cancellationToken = default)
    {
        var result = await identityService.UpdateUserRolesAsync(userId, roles ?? [], cancellationToken);
        if (result.IsSuccess)
            TempData["SuccessMessage"] = "User roles updated. Changes take effect on the user's next sign-in.";
        else
            TempData["ErrorMessage"] = result.Error.Message;

        return RedirectToAction(nameof(UserManagement));
    }
    #endregion
}
