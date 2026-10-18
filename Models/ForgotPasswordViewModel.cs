using System.ComponentModel.DataAnnotations;

namespace SupervisorValidation.Models;

public sealed class ForgotPasswordViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;
}
