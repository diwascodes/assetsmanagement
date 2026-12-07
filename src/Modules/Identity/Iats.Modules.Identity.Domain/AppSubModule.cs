namespace Iats.Modules.Identity.Domain;

/// <summary>
/// Represents a child submodule under a module, mapped database-first to <c>identity.sub_modules</c>.
/// </summary>
public sealed class AppSubModule
{
    public int Id { get; private set; }
    public int ModuleId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    public AppModule Module { get; private set; } = null!;

    private AppSubModule() { }

    public AppSubModule(int moduleId, string code, string name, string? description, int sortOrder, bool isActive = true)
    {
        if (moduleId <= 0)
            throw new ArgumentOutOfRangeException(nameof(moduleId), "ModuleId must be positive.");

        ModuleId = moduleId;
        Update(code, name, description, sortOrder, isActive);
    }

    public void Update(string code, string name, string? description, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("SubModule code cannot be empty.", nameof(code));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("SubModule name cannot be empty.", nameof(name));

        Code = AppModule.NormalizeCode(code);
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}
