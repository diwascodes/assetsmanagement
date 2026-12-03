using System;
using System.Collections.Generic;
using System.Text;

namespace Iats.Modules.Identity.Application;

public interface IUserRolePermissionRepository
{
    Task<IReadOnlyList<string>> GetAllRoles(string roleName, CancellationToken cancellationToken = default);
}
