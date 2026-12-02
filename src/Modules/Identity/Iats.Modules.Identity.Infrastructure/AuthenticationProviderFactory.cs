using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Microsoft.Extensions.Configuration;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class AuthenticationProviderFactory(IEnumerable<IAuthenticationProvider> providers, IConfiguration configuration)
{
    public IAuthenticationProvider GetActiveProvider()
    {
        var configured = configuration["Authentication:Provider"] ?? nameof(AuthenticationProviderType.UsernamePassword);

        if (!Enum.TryParse<AuthenticationProviderType>(configured, out var providerType))
            providerType = AuthenticationProviderType.UsernamePassword;

        return providers.FirstOrDefault(p => p.ProviderType == providerType)
            ?? providers.First(p => p.ProviderType == AuthenticationProviderType.UsernamePassword);
    }
}
