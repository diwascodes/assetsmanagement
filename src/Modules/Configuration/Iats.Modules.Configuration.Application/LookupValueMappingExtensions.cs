using Iats.Modules.Configuration.Domain;

namespace Iats.Modules.Configuration.Application;

public static class LookupValueMappingExtensions
{
    public static LookupValueDto ToDto(this LookupValue entity) =>
        new(entity.Id, entity.LookupType, entity.Code, entity.Name, entity.SortOrder, entity.IsActive);
}
