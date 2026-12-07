using System.ComponentModel.DataAnnotations;

namespace WorkoutTracker;

public sealed record ProgramInput(
    [Required, StringLength(100), RegularExpression(@"[^\r\n]+")] string Name,
    [Required, StringLength(100), RegularExpression(@"[^\r\n]+")] string Type,
    bool IsActive);

public sealed record ExerciseInput(
    [Required, StringLength(100), RegularExpression(@"[^\r\n]+")] string Name,
    [Range(1, int.MaxValue)] int ProgramId,
    bool IsActive);

public sealed record ActivityInput(
    [Required] DateOnly? Date,
    decimal Minutes,
    [StringLength(250), RegularExpression(@"[^\r\n]*")] string? Notes,
    [Range(1, int.MaxValue)] int ExerciseId);

public sealed record ProgramView(int Id, string Name, string Type, bool IsActive);
public sealed record ExerciseView(int Id, string Name, int ProgramId, bool IsActive);
public sealed record ActivityView(int Id, DateOnly Date, decimal Minutes, string? Notes, int ExerciseId);
public sealed record DaySummary(DateOnly Date, decimal TotalMinutes, string Color);
