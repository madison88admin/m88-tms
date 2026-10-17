namespace SupervisorValidation.Models;

public sealed class MyFormRecordViewModel
{
    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string Position { get; init; } = string.Empty;
    public DateOnly? StudyDate { get; init; }
    public DateTime CreatedAt { get; init; }
    public string FormDataJson { get; init; } = "{}";
}

public sealed class FormRecordDetailsViewModel
{
    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string OwnerName { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string Position { get; init; } = string.Empty;
    public DateOnly? StudyDate { get; init; }
    public DateTime CreatedAt { get; init; }
    public string FormJson { get; init; } = string.Empty;
}
