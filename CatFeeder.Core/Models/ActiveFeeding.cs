namespace CatFeeder.Core.Models;

public sealed class ActiveFeeding
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public FeedingSource Source { get; set; }

    public Guid? UserId { get; set; }

    public Guid? ScheduleId { get; set; }

    public string Origin { get; set; } = string.Empty;

    public DateTime StartedAt { get; set; }

    public decimal RequestedGrams { get; set; }

    public decimal DispensedGrams { get; set; }

    public decimal GetRemainingGrams()
    {
        return Math.Max(0m, RequestedGrams - DispensedGrams);
    }
}
