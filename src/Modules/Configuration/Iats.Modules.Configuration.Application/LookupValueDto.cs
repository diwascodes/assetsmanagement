namespace Iats.Modules.Configuration.Application;

public sealed record LookupValueDto(
    int LookupId,
    string LookupType,
    string Code,
    string Name,
    int SortOrder,
    bool IsActive);
