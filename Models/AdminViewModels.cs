using SupervisorValidation.Services;

namespace SupervisorValidation.Models;

/// <summary>Account metadata returned by the Supabase admin user API.</summary>
public sealed class SupabaseAccountRecord
{
    public Guid Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string AccountType { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public DateTimeOffset? CreatedAt { get; init; }
    public DateTimeOffset? LastSignInAt { get; init; }
}

public sealed class AdminAccountRowViewModel
{
    public Guid UserId { get; init; }
    public string Email { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string AccountType { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string Position { get; init; } = string.Empty;
    public int SubmissionCount { get; init; }
    public DateTime? LastSubmissionAt { get; init; }
    public DateTimeOffset? JoinedAt { get; init; }
    public DateTimeOffset? LastSignInAt { get; init; }
}

public sealed class AdminDashboardViewModel
{
    public int TotalAccounts { get; init; }
    public int EmployeeAccounts { get; init; }
    public int SupervisorAccounts { get; init; }
    public int ManagerAccounts { get; init; }
    public int TotalEmployeeSubmissions { get; init; }
    public int TotalSupervisorSubmissions { get; init; }
    public int DistinctEmployeesWithSubmissions { get; init; }
    public int DepartmentsWithData { get; init; }
    public int SubmissionsLast7Days { get; init; }
    public int SubmissionsToday { get; init; }
    public double AverageActiveMinutes { get; init; }
    public double AverageWaitingMinutes { get; init; }
    public double AverageTasksPerResponse { get; init; }
    public double TotalWaitingHours { get; init; }
    public IReadOnlyList<AdminDepartmentStatViewModel> Departments { get; init; } = [];
    public IReadOnlyList<AdminChartBarViewModel> DelayCauses { get; init; } = [];
    public IReadOnlyList<AdminChartBarViewModel> DailyVolume { get; init; } = [];
    public IReadOnlyList<AdminActivityItemViewModel> RecentSubmissions { get; init; } = [];
    public IReadOnlyList<AuditLogEntry> RecentAudit { get; init; } = [];
    public int AuditPage { get; init; } = 1;
    public int AuditPageSize { get; init; } = 5;
    public int AuditTotal { get; init; }
    public int AuditPageCount => AuditPageSize <= 0
        ? 1
        : Math.Max(1, (int)Math.Ceiling(AuditTotal / (double)AuditPageSize));
    public bool AuditConfigured { get; init; }
    public string? AuditWarning { get; init; }
    public string? DataWarning { get; init; }
}

public sealed class AdminDepartmentStatViewModel
{
    public string Department { get; init; } = string.Empty;
    public int Employees { get; init; }
    public int ResponseCount { get; init; }
    public double AverageActiveMinutes { get; init; }
    public double AverageWaitingMinutes { get; init; }
    public double DelayRate { get; init; }
    public DateTime? LastSubmissionAt { get; init; }
}

public sealed class AdminChartBarViewModel
{
    public string Label { get; init; } = string.Empty;
    public double Value { get; init; }
    public string ValueText { get; init; } = string.Empty;
    public double Percent { get; init; }
}

public sealed class AdminActivityItemViewModel
{
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; }
}

public sealed class AdminEmployeesViewModel
{
    public string Department { get; init; } = string.Empty;
    public string Query { get; init; } = string.Empty;
    public IReadOnlyList<AdminAccountRowViewModel> Rows { get; init; } = [];
    public IReadOnlyList<string> Departments { get; init; } = [];
    public IReadOnlyList<string> Roles { get; init; } = [];
    public IReadOnlyList<AdminCreatedAccountRowViewModel> CreatedAccounts { get; init; } = [];
    public int TotalSubmissions { get; init; }
    public int LoadedSubmissions { get; init; }
    public string? DataWarning { get; init; }
    public string? CreatedAccountsWarning { get; init; }
}

/// <summary>An employee account created by an administrator from the admin workspace.</summary>
public sealed class AdminCreatedAccountRowViewModel
{
    public long Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public Guid? UserId { get; init; }
    public string Role { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string CreatedBy { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class AdminCreateEmployeeViewModel : System.ComponentModel.DataAnnotations.IValidatableObject
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    [System.ComponentModel.DataAnnotations.StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    public string Department { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Employee|Supervisor|Manager)$",
        ErrorMessage = "Choose Employee, Supervisor, or Manager.")]
    public string Role { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(8)]
    [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.Compare(nameof(Password),
        ErrorMessage = "The password and confirmation password do not match.")]
    [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    public IEnumerable<System.ComponentModel.DataAnnotations.ValidationResult> Validate(
        System.ComponentModel.DataAnnotations.ValidationContext validationContext)
    {
        if (!ValidationFormViewModel.DepartmentRoles.ContainsKey(Department))
            yield return new System.ComponentModel.DataAnnotations.ValidationResult(
                "Choose a valid department.", [nameof(Department)]);
    }
}

public sealed class AdminDepartmentsViewModel
{
    public IReadOnlyList<AdminDepartmentStatViewModel> Departments { get; init; } = [];
    public int TotalResponses { get; init; }
    public string? DataWarning { get; init; }
}

public sealed class AdminAuditViewModel
{
    public IReadOnlyList<AuditLogEntry> Entries { get; init; } = [];
    public int Total { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 5;
    public string Email { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public IReadOnlyList<string> Actions { get; init; } = [];
    public IReadOnlyList<string> Categories { get; init; } = [];
    public bool AuditConfigured { get; init; }
    public string? AuditWarning { get; init; }
    public int PageCount => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public sealed class AdminUserMaintenanceViewModel
{
    public string Query { get; set; } = string.Empty;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public IReadOnlyList<SupabaseAccountRecord> AllAccounts { get; set; } = [];
    public IReadOnlyList<string> Roles { get; set; } = [];
    public IReadOnlyList<string> Regions { get; set; } = [];
    public IReadOnlyList<AdminUserRowViewModel> Rows { get; set; } = [];
}

public sealed class AdminUserRowViewModel
{
    public Guid UserId { get; init; }
    public string Email { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string AccountType { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Actions { get; set; } = string.Empty;
}
