namespace Iats.Modules.Identity.Application;

public sealed record SubModulePermissionItemDto(
    int SubModuleId,
    int ModuleId,
    string Code,
    string Name,
    bool IsActive,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete);

public sealed record ModulePermissionItemDto(
    int ModuleId,
    string Code,
    string Name,
    bool IsActive,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete,
    IReadOnlyList<SubModulePermissionItemDto> SubModules);

public sealed record RoleModulePermissionMatrixDto(
    Guid RoleId,
    string RoleName,
    IReadOnlyList<ModulePermissionItemDto> Modules);

public sealed record RoleModulePermissionEntryRequest(
    int ModuleId,
    int? SubModuleId,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete);

public sealed record SaveRoleModulePermissionsRequest(
    Guid RoleId,
    IReadOnlyList<RoleModulePermissionEntryRequest> Entries);
