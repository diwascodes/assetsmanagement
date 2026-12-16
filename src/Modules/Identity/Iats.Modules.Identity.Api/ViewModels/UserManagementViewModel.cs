using Iats.Modules.Identity.Application;

namespace Iats.Modules.Identity.Api.ViewModels;

public sealed class UserManagementViewModel
{
    public IReadOnlyList<UserWithRolesDto> Users { get; set; } = [];
    public IReadOnlyList<RoleDto> AvailableRoles { get; set; } = [];
}
