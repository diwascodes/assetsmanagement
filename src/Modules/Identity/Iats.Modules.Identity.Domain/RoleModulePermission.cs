namespace Iats.Modules.Identity.Domain;

/// <summary>
/// Represents role-level CRUD permissions (<c>CanView</c>, <c>CanAdd</c>, <c>CanEdit</c>, <c>CanDelete</c>)
/// assigned to a module or submodule in <c>identity.role_module_permissions</c>.
/// </summary>
public sealed class RoleModulePermission
{
    public int Id { get; private set; }
    public Guid RoleId { get; private set; }
    public int ModuleId { get; private set; }
    public int? SubModuleId { get; private set; }
    public bool CanView { get; private set; }
    public bool CanAdd { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanDelete { get; private set; }

    public AppModule Module { get; private set; } = null!;
    public AppSubModule? SubModule { get; private set; }

    public bool HasAnyPermission => CanView || CanAdd || CanEdit || CanDelete;

    private RoleModulePermission() { }

    public RoleModulePermission(
        Guid roleId,
        int moduleId,
        int? subModuleId,
        bool canView,
        bool canAdd,
        bool canEdit,
        bool canDelete)
    {
        if (roleId == Guid.Empty)
            throw new ArgumentException("RoleId cannot be empty.", nameof(roleId));
        if (moduleId <= 0)
            throw new ArgumentOutOfRangeException(nameof(moduleId), "ModuleId must be positive.");
        if (subModuleId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(subModuleId), "SubModuleId must be positive when specified.");

        RoleId = roleId;
        ModuleId = moduleId;
        SubModuleId = subModuleId;
        UpdatePermissions(canView, canAdd, canEdit, canDelete);
    }

    public void UpdatePermissions(bool canView, bool canAdd, bool canEdit, bool canDelete)
    {
        CanView = canView;
        CanAdd = canAdd;
        CanEdit = canEdit;
        CanDelete = canDelete;
    }
}
