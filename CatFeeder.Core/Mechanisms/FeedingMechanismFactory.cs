using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.Core.Mechanisms;

public sealed class FeedingMechanismFactory
{
    private readonly Dictionary<FeederType, IFeedingMechanism> _mechanisms = new()
    {
        [FeederType.Portioner] = new PortionMechanism(),
        [FeederType.Auger] = new AugerMechanism()
    };

    public IFeedingMechanism Get(FeederType type)
    {
        if (!_mechanisms.TryGetValue(type, out var mechanism))
        {
            throw new DomainException($"Неизвестный тип кормушки: {type}.");
        }

        return mechanism;
    }
}
