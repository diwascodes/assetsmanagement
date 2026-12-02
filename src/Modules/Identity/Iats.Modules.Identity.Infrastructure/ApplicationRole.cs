using Microsoft.AspNetCore.Identity;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() { }

    public ApplicationRole(string roleName) : base(roleName) { }
}
