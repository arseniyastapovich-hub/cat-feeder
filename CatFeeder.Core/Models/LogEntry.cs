namespace CatFeeder.Core.Models;

public enum FeedingOutcome
{
    Completed,
    Partial,
    Failed
}

public sealed class LogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime Time { get; set; }

    public Guid? UserId { get; set; }

    public Guid? FeederId { get; set; }

    public string? UserName { get; set; }

    public string? FeederName { get; set; }

    public string Action { get; set; } = string.Empty;

    public string Result { get; set; } = string.Empty;

    public decimal? DispensedGrams { get; set; }

    public decimal? RequestedGrams { get; set; }

    // У старых записей результат остаётся неизвестным.
    public FeedingOutcome? FeedingOutcome { get; set; }

    public bool? OperationSucceeded { get; set; }
}
