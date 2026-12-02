namespace Iats.Modules.Identity.Application;

public interface IRolePermissionRepository
{
    Task<IReadOnlyList<string>> GetPermissionsForRoleAsync(string roleName, CancellationToken cancellationToken = default);
}
