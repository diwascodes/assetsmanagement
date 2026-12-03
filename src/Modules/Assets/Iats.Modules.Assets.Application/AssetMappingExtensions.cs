using Iats.Modules.Assets.Domain;

namespace Iats.Modules.Assets.Application;

public static class AssetMappingExtensions
{
    public static AssetDto ToDto(this Asset asset) =>
        new(asset.Id, asset.AssetName, asset.AssetClass, asset.IsActive, asset.CreatedAt, asset.UpdatedAt);
}
