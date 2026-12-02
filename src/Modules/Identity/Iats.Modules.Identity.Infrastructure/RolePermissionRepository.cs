using Iats.Modules.Identity.Application;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class RolePermissionRepository(IdentityDbContext dbContext) : IRolePermissionRepository
{
    public async Task<IReadOnlyList<string>> GetPermissionsForRoleAsync(string roleName, CancellationToken cancellationToken = default) =>
        await dbContext.RolePermissions
            .Where(rp => rp.RoleName == roleName)
            .Select(rp => rp.Permission)
            .ToListAsync(cancellationToken);
}
