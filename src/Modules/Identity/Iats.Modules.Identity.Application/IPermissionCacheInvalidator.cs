namespace Iats.Modules.Identity.Application;

public interface IPermissionCacheInvalidator
{
    void InvalidateRole(string roleName);
    void InvalidateAllRoles(IEnumerable<string> roleNames);
}
