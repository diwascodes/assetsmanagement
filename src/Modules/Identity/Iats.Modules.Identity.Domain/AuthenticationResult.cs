namespace Iats.Modules.Identity.Domain;

public sealed record AuthenticationResult(bool Succeeded, string? Reason = null)
{
    public static AuthenticationResult Success() => new(true);
    public static AuthenticationResult Fail(string reason) => new(false, reason);
    public static AuthenticationResult NotSupported(string reason) => new(false, reason);
}
