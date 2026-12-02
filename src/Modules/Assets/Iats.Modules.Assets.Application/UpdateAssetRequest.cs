namespace Iats.Modules.Assets.Application;

public sealed record UpdateAssetRequest(string Name, string? Description, bool IsActive);
