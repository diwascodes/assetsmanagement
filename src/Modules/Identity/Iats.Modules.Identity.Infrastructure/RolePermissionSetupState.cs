using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Identity.Domain;

namespace Iats.Modules.Identity.Infrastructure;

internal sealed class RolePermissionSetupState(
    IRoleModulePermissionRepository roleModulePermissionRepository) : IPermissionSetupState
{
    public Task<bool> HasAnyConfiguredPermissionsAsync(CancellationToken cancellationToken = default) =>
        roleModulePermissionRepository.HasAnyAsync(cancellationToken);
}
