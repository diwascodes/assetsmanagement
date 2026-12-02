using Iats.Modules.Assets.Domain;

namespace Iats.Modules.Assets.Application;

public static class AssetCategoryMappingExtensions
{
    public static AssetCategoryDto ToDto(this AssetCategory category) =>
        new(
            category.Id,
            category.Code,
            category.Name,
            category.Description,
            category.IsActive,
            category.CreatedAt,
            category.UpdatedAt);
}
