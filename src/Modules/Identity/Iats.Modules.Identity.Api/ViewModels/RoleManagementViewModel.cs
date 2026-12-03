using Iats.Modules.Identity.Application;

namespace Iats.Modules.Identity.Api.ViewModels;

public sealed class RoleManagementViewModel
{
    public IReadOnlyList<RoleDto> Roles { get; set; } = [];
    public string NewRoleName { get; set; } = string.Empty;
    public Guid? EditRoleId { get; set; }
    public string? EditRoleName { get; set; }
}
