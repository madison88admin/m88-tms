using System.Security.Claims;

namespace SupervisorValidation.Models;

public static class EmployeeFormsAuthorization
{
    public static bool CanAccess(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
        && (user.HasClaim("account_type", "Supervisor") || user.HasClaim("account_type", "Manager"))
        && GetDepartment(user) is not null;

    public static string? GetDepartment(ClaimsPrincipal user)
    {
        var assignedDepartment = user.FindFirst("department")?.Value;
        if (!string.IsNullOrWhiteSpace(assignedDepartment))
            return assignedDepartment.Trim();

        var registeredDepartment = user.FindFirst("profile_department")?.Value;
        return !string.IsNullOrWhiteSpace(registeredDepartment)
            ? registeredDepartment.Trim()
            : null;
    }
}
