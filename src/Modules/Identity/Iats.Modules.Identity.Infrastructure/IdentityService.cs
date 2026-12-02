using Iats.Modules.Identity.Application;
using Microsoft.AspNetCore.Identity;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) : IIdentityService
{
    public async Task<LoginResult> RegisterUserAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
            return new LoginResult(false, "A user with this email already exists.");

        var user = new ApplicationUser { UserName = request.Email, Email = request.Email };
        var result = await userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
            return new LoginResult(false, string.Join(", ", result.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, "User");
        return new LoginResult(true);
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var result = await signInManager.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded ? new LoginResult(true) : new LoginResult(false, "Invalid email or password.");
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) => signInManager.SignOutAsync();

    public async Task AssignRoleAsync(string email, string role, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
            await userManager.AddToRoleAsync(user, role);
    }
}
