namespace Iats.Modules.Identity.Application;

public sealed record SubModuleDto(
    int Id,
    int ModuleId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive);

public sealed record ModuleDto(
    int Id,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive,
    IReadOnlyList<SubModuleDto> SubModules);

public sealed record SaveModuleRequest(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive = true);

public sealed record SaveSubModuleRequest(
    int ModuleId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive = true);
