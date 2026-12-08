using CatFeeder.Core.Models;

namespace CatFeeder.Core.Mechanisms;

public sealed class AugerMechanism : IFeedingMechanism
{
    public FeederType Type => FeederType.Auger;

    public bool IsContinuous => true;

    public decimal CalculateRequestedGrams(Feeder feeder, decimal amount)
    {
        return amount;
    }

    public decimal CalculateActualGrams(
        Feeder feeder,
        decimal requestedGrams,
        decimal alreadyDispensedGrams,
        decimal availableInHopper,
        TimeSpan step)
    {
        var remaining = Math.Max(0m, requestedGrams - alreadyDispensedGrams);
        var byTime = feeder.AugerRateGramsPerSecond * (decimal)step.TotalSeconds;
        return Math.Min(Math.Min(remaining, byTime), Math.Max(0m, availableInHopper));
    }
}
