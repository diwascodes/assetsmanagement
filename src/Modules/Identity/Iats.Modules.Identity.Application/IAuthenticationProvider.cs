using Iats.Modules.Identity.Domain;

namespace Iats.Modules.Identity.Application;

public interface IAuthenticationProvider
{
    AuthenticationProviderType ProviderType { get; }
    Task<AuthenticationResult> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<AuthenticationResult> SignInAsync(string email, string password, CancellationToken cancellationToken = default);
    Task SignOutAsync(CancellationToken cancellationToken = default);
}
