using System.ComponentModel.DataAnnotations;

namespace SupervisorValidation.Models;

public sealed class ResetPasswordViewModel
{
    [Required, MinLength(8), MaxLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
