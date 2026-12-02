using Microsoft.AspNetCore.Authorization;

namespace Iats.Infrastructure.Common.Authorization;

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}
