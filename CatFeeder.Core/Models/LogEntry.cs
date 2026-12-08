namespace CatFeeder.Core.Models;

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
}
