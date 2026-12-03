using Iats.SharedKernel;

namespace Iats.Modules.Identity.Domain;

public sealed class RolePermission : Entity
{
    public string RoleName { get; private set; } = string.Empty;
    public string Permission { get; private set; } = string.Empty;

    private RolePermission() { }

    public RolePermission(string roleName, string permission)
    {
        RoleName = roleName;
        Permission = permission;
    }

    public void UpdateRoleName(string roleName) => RoleName = roleName;
}
