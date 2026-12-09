using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents a target database lifecycle environment (DEV, QA, UAT, PROD)
/// persisted in <c>wab_meta.wab_environment_master</c>.
/// </summary>
public sealed class WabEnvironment : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsProduction { get; private set; }
    public bool RequiresApproval { get; private set; }
    public string? BadgeCssClass { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public ICollection<WabDatabaseConnection> Connections { get; private set; } = [];

    private WabEnvironment() { }

    public WabEnvironment(
        string code,
        string name,
        string? description,
        int sortOrder,
        bool isProduction,
        bool requiresApproval,
        string? badgeCssClass = null,
        bool isActive = true,
        string? createdBy = null)
    {
        Update(code, name, description, sortOrder, isProduction, requiresApproval, badgeCssClass, isActive, createdBy);
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    internal static WabEnvironment CreateSeed(
        Guid id,
        string code,
        string name,
        string description,
        int sortOrder,
        bool isProduction,
        bool requiresApproval,
        string badgeCssClass,
        DateTimeOffset seededAt)
    {
        var env = new WabEnvironment(code, name, description, sortOrder, isProduction, requiresApproval, badgeCssClass, true, "system");
        env.Id = id;
        env.CreatedAt = seededAt;
        env.UpdatedAt = null;
        return env;
    }

    public void Update(
        string code,
        string name,
        string? description,
        int sortOrder,
        bool isProduction,
        bool requiresApproval,
        string? badgeCssClass,
        bool isActive,
        string? updatedBy = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Environment code cannot be empty.", nameof(code));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Environment name cannot be empty.", nameof(name));

        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
        IsProduction = isProduction;
        RequiresApproval = requiresApproval;
        BadgeCssClass = string.IsNullOrWhiteSpace(badgeCssClass) ? null : badgeCssClass.Trim();
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
