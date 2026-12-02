using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;

namespace Iats.Modules.Identity.Infrastructure.Providers;

public sealed class UsernamePasswordAuthenticationProvider(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : IAuthenticationProvider
{
    public AuthenticationProviderType ProviderType => AuthenticationProviderType.UsernamePassword;

    public async Task<AuthenticationResult> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
            return AuthenticationResult.Fail("Invalid email or password.");

        var isValid = await userManager.CheckPasswordAsync(user, password);
        return isValid ? AuthenticationResult.Success() : AuthenticationResult.Fail("Invalid email or password.");
    }

    public async Task<AuthenticationResult> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var result = await signInManager.PasswordSignInAsync(email, password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded
            ? AuthenticationResult.Success()
            : AuthenticationResult.Fail("Invalid email or password.");
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default) => signInManager.SignOutAsync();
}
