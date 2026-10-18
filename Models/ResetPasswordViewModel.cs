using System.ComponentModel.DataAnnotations;

namespace SupervisorValidation.Models;

public sealed class ResetPasswordViewModel
{
    [StringLength(2048)]
    public string TokenHash { get; set; } = string.Empty;

    [StringLength(4096)]
    public string RecoveryAccessToken { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
