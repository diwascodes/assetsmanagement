using Iats.SharedKernel;

namespace Iats.Modules.Assets.Domain;

public sealed class Asset : AuditableEntity
{
    public string AssetName { get; private set; } = string.Empty;
    public string? AssetClass { get; private set; }
    public bool IsActive { get; private set; } = true;

    private Asset() { }

    public Asset(string name, string? description)
    {
        SetName(name);
        AssetClass = description;
    }

    public void Update(string name, string? description, bool isActive)
    {
        SetName(name);
        AssetClass = description;
        IsActive = isActive;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset name cannot be empty.", nameof(name));

        AssetName = name;
    }
}
