using Iats.SharedKernel;

namespace Iats.Modules.Assets.Domain;

/// <summary>
/// Represents a category used to classify assets, mapped database-first to <c>assets.asset_categories</c>.
/// </summary>
public sealed class AssetCategory : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    private AssetCategory() { }

    public AssetCategory(string code, string name, string? description)
    {
        SetCode(code);
        SetName(name);
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Update(string code, string name, string? description, bool isActive)
    {
        SetCode(code);
        SetName(name);
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        IsActive = isActive;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private void SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Category code cannot be empty.", nameof(code));

        Code = code.Trim().ToUpperInvariant();
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name cannot be empty.", nameof(name));

        Name = name.Trim();
    }
}
