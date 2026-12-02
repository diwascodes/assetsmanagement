using Iats.Modules.Assets.Domain;

namespace Iats.Modules.Assets.Application;

public static class AssetMappingExtensions
{
    public static AssetDto ToDto(this Asset asset) =>
        new(asset.Id, asset.Name, asset.Description, asset.IsActive, asset.CreatedAt, asset.UpdatedAt);
}
