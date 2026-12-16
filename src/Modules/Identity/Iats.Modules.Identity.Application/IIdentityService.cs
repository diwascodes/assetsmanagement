using Iats.SharedKernel;

namespace Iats.Modules.Identity.Application;

public interface IIdentityService
{
    Task<LoginResult> RegisterUserAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(CancellationToken cancellationToken = default);
    Task AssignRoleAsync(string email, string role, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<Result<RoleDto>> GetRoleByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<RoleDto>> CreateRoleAsync(string roleName, CancellationToken cancellationToken = default);
    Task<Result<RoleDto>> UpdateRoleAsync(Guid id, string roleName, CancellationToken cancellationToken = default);
    Task<Result> DeleteRoleAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserWithRolesDto>> GetUsersWithRolesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UserWithRolesDto>>([]);

    Task<Result> UpdateUserRolesAsync(Guid userId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(Error.Validation("Users.NotImplemented", "Not implemented.")));
}
