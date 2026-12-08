namespace Iats.Modules.Identity.Domain;

public interface IRoleModulePermissionRepository
{
    Task<IReadOnlyList<RoleModulePermission>> GetByRoleIdAsync(Guid roleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoleModulePermission>> GetByRoleNameAsync(string roleName, CancellationToken cancellationToken = default);
    Task<bool> HasAnyAsync(CancellationToken cancellationToken = default);
    Task SaveForRoleAsync(Guid roleId, IReadOnlyList<RoleModulePermission> entries, CancellationToken cancellationToken = default);
}
