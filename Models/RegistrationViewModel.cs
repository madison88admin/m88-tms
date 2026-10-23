using System.ComponentModel.DataAnnotations;

namespace SupervisorValidation.Models;

public sealed class RegistrationViewModel : IValidatableObject
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Department { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(Employee|Supervisor|Manager)$", ErrorMessage = "Choose Employee, Supervisor, or Manager.")]
    public string Role { get; set; } = string.Empty;

    [Required, MinLength(8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password), ErrorMessage = "The password and confirmation password do not match."), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "Enter the six-digit verification code.")]
    public string Code { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!ValidationFormViewModel.DepartmentRoles.ContainsKey(Department))
            yield return new ValidationResult("Choose a valid department.", [nameof(Department)]);
    }
}
