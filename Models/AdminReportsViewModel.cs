namespace SupervisorValidation.Models;

/// <summary>Counts shown beside each report card on the administrator export page.</summary>
public sealed class AdminReportsViewModel
{
    public int EmployeeFormCount { get; init; }
    public int SupervisorFormCount { get; init; }
    public int ManagerFormCount { get; init; }
    public int EmployeeCount { get; init; }
    public int DepartmentCount { get; init; }
    public string? DataWarning { get; init; }

    public int FormCount => EmployeeFormCount + SupervisorFormCount + ManagerFormCount;
}

/// <summary>A prepared report table rendered by the printable PDF view.</summary>
public sealed class AdminReportPrintViewModel
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<IReadOnlyList<string?>> Rows { get; init; } = [];
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.UtcNow;
}