namespace CatFeeder.Core.Models;

public sealed class Feeder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OwnerId { get; set; }

    public string Name { get; set; } = string.Empty;

    public FeederType Type { get; set; }

    public List<string> Labels { get; set; } = new();

    public decimal CapacityGrams { get; set; }

    public decimal HopperGrams { get; set; }

    public decimal BowlGrams { get; set; }

    public decimal PortionGrams { get; set; } = 10m;

    public decimal AugerRateGramsPerSecond { get; set; } = 2m;

    public ActiveFeeding? ActiveFeeding { get; set; }

    public bool HopperEmptyAnnounced { get; set; }

    public bool BowlEmptyAnnounced { get; set; }

    public FeedingState GetFeedingState()
    {
        return ActiveFeeding is null ? FeedingState.Idle : FeedingState.Dispensing;
    }

    public bool IsHopperEmpty()
    {
        return HopperGrams <= 0.0001m;
    }
}
