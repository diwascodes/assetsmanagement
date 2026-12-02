namespace Iats.Modules.Assets.Domain;

public sealed class AssetNotFoundException(Guid id) : Exception($"Asset with id '{id}' was not found.");
