using Iats.SharedKernel;

namespace Iats.Modules.Assets.Domain;

public sealed class Asset : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string SubName { get; set; }

    private Asset() { }

    public Asset(string name, string? description)
    {
        SetName(name);
        Description = description;
    }

    public void Update(string name, string? description, bool isActive)
    {
        SetName(name);
        Description = description;
        IsActive = isActive;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset name cannot be empty.", nameof(name));

        Name = name;
    }
}
