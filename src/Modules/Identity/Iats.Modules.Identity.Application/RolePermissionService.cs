using Iats.Modules.Identity.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Identity.Application;

public sealed class RolePermissionService(
    IIdentityService identityService,
    IModuleRepository moduleRepository,
    IRoleModulePermissionRepository roleModulePermissionRepository,
    IPermissionCacheInvalidator cacheInvalidator) : IRolePermissionService
{
    public async Task<Result<RoleModulePermissionMatrixDto>> GetMatrixForRoleAsync(
        Guid roleId,
        CancellationToken cancellationToken = default)
    {
        var roleResult = await identityService.GetRoleByIdAsync(roleId, cancellationToken);
        if (roleResult.IsFailure)
            return Result.Failure<RoleModulePermissionMatrixDto>(roleResult.Error);

        var modules = await moduleRepository.GetTreeAsync(cancellationToken);
        var saved = await roleModulePermissionRepository.GetByRoleIdAsync(roleId, cancellationToken);
        var savedByKey = saved.ToDictionary(p => (p.ModuleId, p.SubModuleId));

        var moduleItems = modules.Select(module =>
        {
            savedByKey.TryGetValue((module.Id, null), out var modPerm);

            var subModuleItems = module.SubModules
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => s.Name)
                .Select(sub =>
                {
                    savedByKey.TryGetValue((module.Id, sub.Id), out var subPerm);
                    return new SubModulePermissionItemDto(
                        sub.Id,
                        sub.ModuleId,
                        sub.Code,
                        sub.Name,
                        sub.IsActive,
                        subPerm?.CanView ?? false,
                        subPerm?.CanAdd ?? false,
                        subPerm?.CanEdit ?? false,
                        subPerm?.CanDelete ?? false);
                })
                .ToList();

            return new ModulePermissionItemDto(
                module.Id,
                module.Code,
                module.Name,
                module.IsActive,
                modPerm?.CanView ?? false,
                modPerm?.CanAdd ?? false,
                modPerm?.CanEdit ?? false,
                modPerm?.CanDelete ?? false,
                subModuleItems);
        }).ToList();

        return Result.Success(new RoleModulePermissionMatrixDto(
            roleResult.Value.Id,
            roleResult.Value.Name,
            moduleItems));
    }

    public async Task<Result> SaveForRoleAsync(
        SaveRoleModulePermissionsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.RoleId == Guid.Empty)
            return Result.Failure(Error.Validation("RolePermissions.InvalidRole", "Please select a valid role."));

        var roleResult = await identityService.GetRoleByIdAsync(request.RoleId, cancellationToken);
        if (roleResult.IsFailure)
            return Result.Failure(roleResult.Error);

        var modules = await moduleRepository.GetTreeAsync(cancellationToken);
        var moduleIds = modules.Select(m => m.Id).ToHashSet();
        var subModuleToModule = modules
            .SelectMany(m => m.SubModules)
            .ToDictionary(s => s.Id, s => s.ModuleId);

        var deduplicated = new Dictionary<(int ModuleId, int? SubModuleId), RoleModulePermission>();

        foreach (var entry in request.Entries ?? [])
        {
            if (!moduleIds.Contains(entry.ModuleId))
            {
                return Result.Failure(Error.Validation(
                    "RolePermissions.InvalidModule",
                    $"Module '{entry.ModuleId}' does not exist."));
            }

            if (entry.SubModuleId.HasValue)
            {
                if (!subModuleToModule.TryGetValue(entry.SubModuleId.Value, out var parentModuleId)
                    || parentModuleId != entry.ModuleId)
                {
                    return Result.Failure(Error.Validation(
                        "RolePermissions.InvalidSubModule",
                        $"SubModule '{entry.SubModuleId.Value}' does not belong to module '{entry.ModuleId}'."));
                }
            }

            var permission = new RoleModulePermission(
                request.RoleId,
                entry.ModuleId,
                entry.SubModuleId,
                entry.CanView,
                entry.CanAdd,
                entry.CanEdit,
                entry.CanDelete);

            deduplicated[(entry.ModuleId, entry.SubModuleId)] = permission;
        }

        var entriesToSave = deduplicated.Values.Where(p => p.HasAnyPermission).ToList();
        await roleModulePermissionRepository.SaveForRoleAsync(request.RoleId, entriesToSave, cancellationToken);
        cacheInvalidator.InvalidateRole(roleResult.Value.Name);

        return Result.Success();
    }

    public Task<bool> HasAnyConfiguredPermissionsAsync(CancellationToken cancellationToken = default) =>
        roleModulePermissionRepository.HasAnyAsync(cancellationToken);
}
