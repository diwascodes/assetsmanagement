namespace Iats.Modules.Identity.Application;

public interface IIdentityService
{
    Task<LoginResult> RegisterUserAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(CancellationToken cancellationToken = default);
    Task AssignRoleAsync(string email, string role, CancellationToken cancellationToken = default);
}
