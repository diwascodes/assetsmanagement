using Iats.Modules.Identity.Application;

namespace Iats.Modules.Identity.Api.ViewModels;

public sealed class RolePermissionsViewModel
{
    public IReadOnlyList<RoleDto> Roles { get; set; } = [];
    public Guid? SelectedRoleId { get; set; }
    public RoleModulePermissionMatrixDto? Matrix { get; set; }
}
