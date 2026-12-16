using System.Diagnostics.CodeAnalysis;
using CatFeeder.Core.Models;

namespace CatFeeder.Core.Services;

public sealed class FeederService
{
    private readonly AppState _state;
    private readonly JournalService _journal;

    public FeederService(AppState state, JournalService journal)
    {
        _state = state;
        _journal = journal;
    }

    public IReadOnlyList<Feeder> GetVisibleFeeders(User actor)
    {
        var query = actor.Role == UserRole.Administrator
            ? _state.Feeders
            : _state.Feeders.Where(feeder => feeder.OwnerId == actor.Id);

        return query
            .OrderBy(feeder => feeder.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public Feeder GetVisibleFeeder(User actor, Guid feederId)
    {
        var feeder = _state.Feeders.FirstOrDefault(candidate => candidate.Id == feederId);
        if (feeder is null)
        {
            Deny(actor, null, LogActions.AccessDenied, "Отказ: кормушка не найдена.");
        }

        if (actor.Role != UserRole.Administrator && feeder.OwnerId != actor.Id)
        {
            Deny(actor, feeder, LogActions.AccessDenied, "Отказ: кормушка принадлежит другому владельцу.");
        }

        return feeder;
    }

    public Feeder AddFeeder(
        User actor,
        Guid ownerId,
        string name,
        FeederType type,
        decimal capacityGrams,
        decimal initialHopperGrams,
        decimal portionGrams,
        decimal augerRateGramsPerSecond)
    {
        if (actor.Role != UserRole.Administrator)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: добавлять кормушки может только администратор.");
        }

        var owner = _state.Users.FirstOrDefault(user => user.Id == ownerId);
        if (owner is null || owner.Role != UserRole.Owner)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: владелец не найден или не является владельцем.");
        }

        var normalizedName = (name ?? string.Empty).Trim();
        if (normalizedName.Length is < 1 or > 80)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: название кормушки должно содержать от 1 до 80 символов.");
        }

        if (capacityGrams <= 0m || capacityGrams > 100_000m)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: ёмкость бака должна быть положительной.");
        }

        if (initialHopperGrams < 0m || initialHopperGrams > capacityGrams)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: начальный запас не может превышать ёмкость бака.");
        }

        if (portionGrams <= 0m || portionGrams > 10_000m)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: масса порции должна быть положительной.");
        }

        if (augerRateGramsPerSecond <= 0m || augerRateGramsPerSecond > 10_000m)
        {
            Deny(actor, null, LogActions.AddFeeder, "Отказ: скорость шнека должна быть положительной.");
        }

        var feeder = new Feeder
        {
            OwnerId = owner.Id,
            Name = normalizedName,
            Type = type,
            CapacityGrams = capacityGrams,
            HopperGrams = initialHopperGrams,
            BowlGrams = 0m,
            PortionGrams = portionGrams,
            AugerRateGramsPerSecond = augerRateGramsPerSecond,
            HopperEmptyAnnounced = initialHopperGrams <= 0.0001m,
            BowlEmptyAnnounced = true
        };

        _state.Feeders.Add(feeder);
        _journal.Append(
            actor,
            feeder,
            LogActions.AddFeeder,
            $"Добавлена кормушка «{feeder.Name}» ({DisplayNames.FeederTypeName(feeder.Type)}) " +
            $"для владельца «{owner.DisplayName}».");

        return feeder;
    }

    public void SetLabels(User actor, Guid feederId, IEnumerable<string> labels)
    {
        var feeder = FindFeeder(feederId);
        if (actor.Role != UserRole.Owner || feeder.OwnerId != actor.Id)
        {
            Deny(actor, feeder, LogActions.ChangeLabels, "Отказ: изменять метки может только владелец кормушки.");
        }

        var normalized = NormalizeLabelsOrDeny(actor, feeder, labels);
        if (feeder.Labels.SequenceEqual(normalized, StringComparer.Ordinal))
        {
            return;
        }

        var before = feeder.Labels.Count == 0 ? "нет" : string.Join(", ", feeder.Labels);
        feeder.Labels = normalized;
        var after = feeder.Labels.Count == 0 ? "нет" : string.Join(", ", feeder.Labels);
        _journal.Append(
            actor,
            feeder,
            LogActions.ChangeLabels,
            $"Метки изменены: было [{before}], стало [{after}].");
    }

    public decimal ReplenishHopper(User actor, Guid feederId, decimal grams)
    {
        var feeder = FindFeeder(feederId);
        if (actor.Role != UserRole.Owner || feeder.OwnerId != actor.Id)
        {
            Deny(actor, feeder, LogActions.Replenish, "Отказ: пополнять бак может только владелец кормушки.");
        }

        if (grams <= 0m)
        {
            Deny(actor, feeder, LogActions.Replenish, "Отказ: количество корма должно быть положительным.");
        }

        if (grams > feeder.CapacityGrams - feeder.HopperGrams)
        {
            Deny(
                actor,
                feeder,
                LogActions.Replenish,
                $"Отказ: не помещается в бак. Свободно {Math.Max(0m, feeder.CapacityGrams - feeder.HopperGrams):0.###} г.");
        }

        feeder.HopperGrams += grams;
        if (feeder.HopperEmptyAnnounced)
        {
            feeder.HopperEmptyAnnounced = false;
            _journal.Append(actor, feeder, LogActions.HopperSensor, "В баке появился корм.");
        }
        _journal.Append(
            actor,
            feeder,
            LogActions.Replenish,
            $"Бак пополнен на {grams:0.###} г. Сейчас {feeder.HopperGrams:0.###} из {feeder.CapacityGrams:0.###} г.",
            operationSucceeded: true);

        return feeder.HopperGrams;
    }

    public void SetSimulationSpeed(User actor, int multiplier)
    {
        if (actor.Role != UserRole.Administrator)
        {
            Deny(actor, null, LogActions.ChangeSpeed, "Отказ: скорость симуляции меняет только администратор.");
        }

        if (!SimulationSpeeds.IsAllowed(multiplier))
        {
            Deny(actor, null, LogActions.ChangeSpeed, "Отказ: недопустимая скорость симуляции.");
        }

        var oldMultiplier = _state.SimulationSpeedMultiplier;
        _state.SimulationSpeedMultiplier = multiplier;
        _journal.Append(
            actor,
            null,
            LogActions.ChangeSpeed,
            $"Скорость симуляции: {SimulationSpeeds.GetTitle(oldMultiplier)} → {SimulationSpeeds.GetTitle(multiplier)}.");
    }

    private Feeder FindFeeder(Guid feederId)
    {
        var feeder = _state.Feeders.FirstOrDefault(candidate => candidate.Id == feederId);
        if (feeder is null)
        {
            throw new DomainException("Кормушка не найдена.");
        }

        return feeder;
    }

    private List<string> NormalizeLabelsOrDeny(User actor, Feeder feeder, IEnumerable<string> labels)
    {
        try
        {
            return NormalizeLabels(labels);
        }
        catch (DomainException ex)
        {
            Deny(actor, feeder, LogActions.ChangeLabels, $"Отказ: {ex.Message}");
            return new List<string>();
        }
    }

    private static List<string> NormalizeLabels(IEnumerable<string> labels)
    {
        var result = new List<string>();
        foreach (var raw in labels)
        {
            var label = (raw ?? string.Empty).Trim();
            if (label.Length == 0)
            {
                continue;
            }

            if (label.Length > 40)
            {
                throw new DomainException("Метка не может быть длиннее 40 символов.");
            }

            if (result.Any(existing => string.Equals(existing, label, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DomainException($"Метка «{label}» уже добавлена.");
            }

            result.Add(label);
        }

        return result;
    }

    [DoesNotReturn]
    private void Deny(User actor, Feeder? feeder, string action, string message)
    {
        _journal.Append(actor, feeder, action, message);
        throw new DomainException(message);
    }
}
