using CatFeeder.Core.Models;

namespace CatFeeder.Core.Mechanisms;

public interface IFeedingMechanism
{
    FeederType Type { get; }

    bool IsContinuous { get; }

    /// <summary>
    /// Переводит пользовательскую величину (порции для дозатора, граммы для шнека)
    /// в запрошенную массу корма.
    /// </summary>
    decimal CalculateRequestedGrams(Feeder feeder, decimal amount);

    /// <summary>
    /// Рассчитывает фактическую выдачу за шаг с учётом остатка бака и уже выданной массы.
    /// </summary>
    decimal CalculateActualGrams(
        Feeder feeder,
        decimal requestedGrams,
        decimal alreadyDispensedGrams,
        decimal availableInHopper,
        TimeSpan step);
}
