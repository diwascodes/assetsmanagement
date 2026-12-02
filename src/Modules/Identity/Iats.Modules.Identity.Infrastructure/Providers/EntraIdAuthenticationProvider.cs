using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Microsoft.Extensions.Logging;

namespace Iats.Modules.Identity.Infrastructure.Providers;

public sealed class EntraIdAuthenticationProvider(ILogger<EntraIdAuthenticationProvider> logger) : IAuthenticationProvider
{
    public AuthenticationProviderType ProviderType => AuthenticationProviderType.EntraId;

    public Task<AuthenticationResult> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("Entra ID authentication is not yet implemented.");
        return Task.FromResult(AuthenticationResult.NotSupported("Entra ID authentication is not yet implemented."));
    }

    public Task<AuthenticationResult> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("Entra ID authentication is not yet implemented.");
        return Task.FromResult(AuthenticationResult.NotSupported("Entra ID authentication is not yet implemented."));
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
