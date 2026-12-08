using CatFeeder.Core.Models;

namespace CatFeeder.Core.Mechanisms;

public sealed class PortionMechanism : IFeedingMechanism
{
    public FeederType Type => FeederType.Portioner;

    public bool IsContinuous => false;

    public decimal CalculateRequestedGrams(Feeder feeder, decimal amount)
    {
        return amount * feeder.PortionGrams;
    }

    public decimal CalculateActualGrams(
        Feeder feeder,
        decimal requestedGrams,
        decimal alreadyDispensedGrams,
        decimal availableInHopper,
        TimeSpan step)
    {
        var remaining = Math.Max(0m, requestedGrams - alreadyDispensedGrams);
        return Math.Min(remaining, Math.Max(0m, availableInHopper));
    }
}
