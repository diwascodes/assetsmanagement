namespace Iats.Modules.Identity.Application;

public sealed record UserWithRolesDto(
    Guid Id,
    string Email,
    string UserName,
    IReadOnlyList<string> Roles);
