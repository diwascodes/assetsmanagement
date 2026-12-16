namespace Iats.Infrastructure.Common.Authorization;

/// <summary>
/// Reports whether any role-based menu/module permissions have been configured.
/// </summary>
public interface IPermissionSetupState
{
    Task<bool> HasAnyConfiguredPermissionsAsync(CancellationToken cancellationToken = default);
}
