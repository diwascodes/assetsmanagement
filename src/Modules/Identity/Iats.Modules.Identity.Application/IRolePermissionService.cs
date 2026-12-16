using Iats.SharedKernel;

namespace Iats.Modules.Identity.Application;

public interface IRolePermissionService
{
    Task<Result<RoleModulePermissionMatrixDto>> GetMatrixForRoleAsync(Guid roleId, CancellationToken cancellationToken = default);
    Task<Result> SaveForRoleAsync(SaveRoleModulePermissionsRequest request, CancellationToken cancellationToken = default);
    Task<bool> HasAnyConfiguredPermissionsAsync(CancellationToken cancellationToken = default);
    Task SyncWabMenusAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
