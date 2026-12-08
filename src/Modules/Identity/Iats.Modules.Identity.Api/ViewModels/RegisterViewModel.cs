using System.ComponentModel.DataAnnotations;

namespace Iats.Modules.Identity.Api.ViewModels;

public sealed class RegisterViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8)]
    public string Password { get; set; } = string.Empty;

    public string? ConfirmPassword { get; set; }
}
