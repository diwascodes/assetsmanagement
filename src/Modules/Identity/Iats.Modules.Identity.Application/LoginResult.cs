namespace Iats.Modules.Identity.Application;

public sealed record LoginResult(bool Succeeded, string? Reason = null);
