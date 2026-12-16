namespace CatFeeder.Core.Models;

public sealed class ScheduledFeeding
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public int Day { get; set; }

    public TimeOnly Time { get; set; }

    public int Portions { get; set; }

    public decimal TargetGrams { get; set; }

    public ScheduledFeeding Clone()
    {
        return new ScheduledFeeding
        {
            Id = Id,
            Day = Day,
            Time = Time,
            Portions = Portions,
            TargetGrams = TargetGrams
        };
    }
}

public sealed class Schedule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AuthorId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int CycleDays { get; set; } = 1;

    public List<ScheduledFeeding> Feedings { get; set; } = new();
}

public sealed class ScheduleAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid FeederId { get; set; }

    public Guid ScheduleId { get; set; }

    public DateTime StartCycleTime { get; set; }

    public HashSet<string> CompletedEventKeys { get; set; } = new(StringComparer.Ordinal);
}
