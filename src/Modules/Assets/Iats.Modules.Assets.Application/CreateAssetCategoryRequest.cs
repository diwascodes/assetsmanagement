namespace Iats.Modules.Assets.Application;

public sealed record CreateAssetCategoryRequest(string Code, string Name, string? Description);
