namespace Iats.Modules.Assets.Application;

public sealed record UpdateAssetCategoryRequest(string Code, string Name, string? Description, bool IsActive);
