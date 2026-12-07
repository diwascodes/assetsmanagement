namespace Iats.Modules.Identity.Domain;

/// <summary>
/// Represents a top-level RBAC module mapped database-first to <c>identity.modules</c>.
/// </summary>
public sealed class AppModule
{
    public int Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<AppSubModule> SubModules { get; private set; } = [];

    private AppModule() { }

    public AppModule(string code, string name, string? description, int sortOrder, bool isActive = true)
    {
        Update(code, name, description, sortOrder, isActive);
    }

    public void Update(string code, string name, string? description, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Module code cannot be empty.", nameof(code));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Module name cannot be empty.", nameof(name));

        Code = NormalizeCode(code);
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public static string NormalizeCode(string code) =>
        code.Trim().Replace(' ', '_').ToUpperInvariant();
}
