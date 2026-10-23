using System.ComponentModel.DataAnnotations;

namespace SupervisorValidation.Models;

public sealed class ForgotPasswordViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;
}

public sealed class PasswordResetOtpVerificationViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "Enter the six-digit OTP code.")]
    public string Code { get; set; } = string.Empty;
}
