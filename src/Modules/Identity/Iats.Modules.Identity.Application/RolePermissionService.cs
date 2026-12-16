using Iats.Modules.Identity.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Identity.Application;

public sealed class RolePermissionService(
    IIdentityService identityService,
    IModuleRepository moduleRepository,
    IRoleModulePermissionRepository roleModulePermissionRepository,
    IPermissionCacheInvalidator cacheInvalidator,
    IWabMenuDefinitionProvider? wabMenuProvider = null) : IRolePermissionService
{
    public async Task<Result<RoleModulePermissionMatrixDto>> GetMatrixForRoleAsync(
        Guid roleId,
        CancellationToken cancellationToken = default)
    {
        var roleResult = await identityService.GetRoleByIdAsync(roleId, cancellationToken);
        if (roleResult.IsFailure)
            return Result.Failure<RoleModulePermissionMatrixDto>(roleResult.Error);

        await SyncWabMenusAsync(cancellationToken);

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

    public async Task SyncWabMenusAsync(CancellationToken cancellationToken = default)
    {
        if (wabMenuProvider is null)
            return;

        var groups = await wabMenuProvider.GetMenuGroupsAsync(cancellationToken);
        if (groups.Count == 0)
            return;

        var existingModules = await moduleRepository.GetTreeAsync(cancellationToken);
        var anyChanged = false;

        foreach (var group in groups)
        {
            var groupCode = AppModule.NormalizeCode(group.Code);
            var groupName = Truncate(group.Name, 100);
            var groupDesc = TruncateNullable(group.Description, 300);

            var existingMod = existingModules.FirstOrDefault(
                m => string.Equals(m.Code, groupCode, StringComparison.OrdinalIgnoreCase));

            int moduleId;
            IReadOnlyCollection<AppSubModule> existingSubs;

            if (existingMod is null)
            {
                var createdMod = new AppModule(groupCode, groupName, groupDesc, group.SortOrder, isActive: true);
                await moduleRepository.AddModuleAsync(createdMod, cancellationToken);
                moduleId = createdMod.Id;
                existingSubs = [];
                anyChanged = true;
            }
            else
            {
                moduleId = existingMod.Id;
                existingSubs = existingMod.SubModules.ToList();
                if (!string.Equals(existingMod.Name, groupName, StringComparison.Ordinal) ||
                    !string.Equals(existingMod.Description, groupDesc, StringComparison.Ordinal) ||
                    existingMod.SortOrder != group.SortOrder ||
                    !existingMod.IsActive)
                {
                    var trackedMod = await moduleRepository.GetModuleByIdAsync(existingMod.Id, cancellationToken);
                    if (trackedMod is not null)
                    {
                        trackedMod.Update(groupCode, groupName, groupDesc, group.SortOrder, isActive: true);
                        await moduleRepository.UpdateModuleAsync(trackedMod, cancellationToken);
                        anyChanged = true;
                    }
                }
            }

            if (moduleId <= 0)
                continue;

            var desiredCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in group.Items)
            {
                var itemCode = AppModule.NormalizeCode(item.Code);
                if (itemCode.Length > 50)
                    itemCode = itemCode[..50];

                desiredCodes.Add(itemCode);

                var itemName = Truncate(item.Name, 100);
                var itemDesc = TruncateNullable(item.Description, 300);

                var existingSub = existingSubs.FirstOrDefault(
                    s => string.Equals(s.Code, itemCode, StringComparison.OrdinalIgnoreCase));

                if (existingSub is null)
                {
                    var createdSub = new AppSubModule(moduleId, itemCode, itemName, itemDesc, item.SortOrder, isActive: true);
                    await moduleRepository.AddSubModuleAsync(createdSub, cancellationToken);
                    anyChanged = true;
                }
                else if (!string.Equals(existingSub.Name, itemName, StringComparison.Ordinal) ||
                         !string.Equals(existingSub.Description, itemDesc, StringComparison.Ordinal) ||
                         existingSub.SortOrder != item.SortOrder ||
                         !existingSub.IsActive)
                {
                    var trackedSub = await moduleRepository.GetSubModuleByIdAsync(existingSub.Id, cancellationToken);
                    if (trackedSub is not null)
                    {
                        trackedSub.Update(itemCode, itemName, itemDesc, item.SortOrder, isActive: true);
                        await moduleRepository.UpdateSubModuleAsync(trackedSub, cancellationToken);
                        anyChanged = true;
                    }
                }
            }

            foreach (var staleSub in existingSubs.Where(s => !desiredCodes.Contains(s.Code)))
            {
                var trackedStale = await moduleRepository.GetSubModuleByIdAsync(staleSub.Id, cancellationToken);
                if (trackedStale is not null)
                {
                    await moduleRepository.DeleteSubModuleAsync(trackedStale, cancellationToken);
                    anyChanged = true;
                }
            }
        }

        if (anyChanged)
        {
            var roles = await identityService.GetRolesAsync(cancellationToken);
            foreach (var role in roles)
                cacheInvalidator.InvalidateRole(role.Name);
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string? TruncateNullable(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
