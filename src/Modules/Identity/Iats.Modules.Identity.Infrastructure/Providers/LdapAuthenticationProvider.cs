using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Microsoft.Extensions.Logging;

namespace Iats.Modules.Identity.Infrastructure.Providers;

public sealed class LdapAuthenticationProvider(ILogger<LdapAuthenticationProvider> logger) : IAuthenticationProvider
{
    public AuthenticationProviderType ProviderType => AuthenticationProviderType.Ldap;

    public Task<AuthenticationResult> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("LDAP authentication is not yet implemented.");
        return Task.FromResult(AuthenticationResult.NotSupported("LDAP authentication is not yet implemented."));
    }

    public Task<AuthenticationResult> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("LDAP authentication is not yet implemented.");
        return Task.FromResult(AuthenticationResult.NotSupported("LDAP authentication is not yet implemented."));
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
