using Microsoft.EntityFrameworkCore;

namespace WorkoutTracker;

public sealed class TrainingProgram
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class Exercise
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int ProgramId { get; set; }
    public bool IsActive { get; set; }
    public TrainingProgram Program { get; set; } = null!;
}

public sealed class Activity
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal Minutes { get; set; }
    public string? Notes { get; set; }
    public int ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;
}

public sealed class TrackerDb(DbContextOptions<TrackerDb> options) : DbContext(options)
{
    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Activity> Activities => Set<Activity>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Exercise>()
            .HasOne(x => x.Program).WithMany().HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Activity>()
            .HasOne(x => x.Exercise).WithMany().HasForeignKey(x => x.ExerciseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Activity>().HasIndex(x => x.Date);
    }
}
