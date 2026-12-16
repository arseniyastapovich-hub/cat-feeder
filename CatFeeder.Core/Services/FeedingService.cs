using CatFeeder.Core.Mechanisms;
using CatFeeder.Core.Models;
using System.Diagnostics.CodeAnalysis;

namespace CatFeeder.Core.Services;

public sealed record FeedingStartResult(
    bool Started,
    bool Completed,
    decimal ActualGrams,
    bool IsPartial,
    string Message);

public sealed class FeedingService
{
    private const decimal Epsilon = 0.0001m;

    private readonly AppState _state;
    private readonly JournalService _journal;
    private readonly FeedingMechanismFactory _mechanisms;

    public FeedingService(AppState state, JournalService journal, FeedingMechanismFactory mechanisms)
    {
        _state = state;
        _journal = journal;
        _mechanisms = mechanisms;
    }

    public FeedingStartResult StartManualFeeding(User actor, Guid feederId, decimal amount)
    {
        var feeder = _state.Feeders.FirstOrDefault(candidate => candidate.Id == feederId);
        if (feeder is null)
        {
            Deny(actor, null, LogActions.ManualFeeding, "Отказ: кормушка не найдена.");
        }

        if (actor.Role != UserRole.Owner)
        {
            Deny(actor, feeder, LogActions.ManualFeeding, "Отказ: администратор не может выдавать корм вручную.");
        }

        if (feeder.OwnerId != actor.Id)
        {
            Deny(actor, feeder, LogActions.ManualFeeding, "Отказ: кормушка принадлежит другому владельцу.");
        }

        return StartInternal(
            feeder,
            FeedingSource.Manual,
            actor,
            scheduleId: null,
            origin: "Ручная команда",
            amount);
    }

    public FeedingStartResult StartScheduledFeeding(
        Feeder feeder,
        Schedule schedule,
        ScheduledFeeding scheduledFeeding)
    {
        var owner = _state.Users.FirstOrDefault(user => user.Id == schedule.AuthorId);
        if (owner?.Role != UserRole.Owner || schedule.AuthorId != feeder.OwnerId)
        {
            _journal.Append(
                owner,
                feeder,
                LogActions.AutomaticFeeding,
                "Отказ: расписание принадлежит другому владельцу.", feedingOutcome: FeedingOutcome.Failed);
            return new FeedingStartResult(false, false, 0m, false, "Расписание принадлежит другому владельцу.");
        }

        var amount = feeder.Type == FeederType.Portioner
            ? scheduledFeeding.Portions
            : scheduledFeeding.TargetGrams;

        var origin =
            $"Расписание «{schedule.Name}», день {scheduledFeeding.Day}, " +
            $"{scheduledFeeding.Time:HH:mm}";

        try
        {
            return StartInternal(
                feeder,
                FeedingSource.Schedule,
                owner,
                schedule.Id,
                origin,
                amount);
        }
        catch (DomainException ex)
        {
            return new FeedingStartResult(false, false, 0m, false, ex.Message);
        }
    }

    public void AdvanceActiveFeedings(TimeSpan step)
    {
        foreach (var feeder in _state.Feeders.Where(candidate => candidate.ActiveFeeding is not null))
        {
            var active = feeder.ActiveFeeding!;
            var mechanism = _mechanisms.Get(feeder.Type);
            var user = ResolveUser(active.UserId);
            var action = ActionFor(active.Source);

            var actual = mechanism.CalculateActualGrams(
                feeder,
                active.RequestedGrams,
                active.DispensedGrams,
                feeder.HopperGrams,
                step);

            if (actual > 0m)
            {
                TransferToBowl(feeder, actual, user);
                active.DispensedGrams += actual;
            }

            if (active.DispensedGrams + Epsilon >= active.RequestedGrams)
            {
                CompleteFeeding(feeder, active, action, user);
            }
            else if (feeder.HopperGrams <= Epsilon)
            {
                CompleteFeeding(feeder, active, action, user);
            }
        }
    }

    private FeedingStartResult StartInternal(
        Feeder feeder,
        FeedingSource source,
        User? user,
        Guid? scheduleId,
        string origin,
        decimal amount)
    {
        var action = ActionFor(source);

        if (feeder.ActiveFeeding is not null)
        {
            Deny(user, feeder, action, "Отказ: кормушка уже выполняет выдачу.");
        }

        if (amount > int.MaxValue && feeder.Type == FeederType.Portioner)
        {
            Deny(user, feeder, action, "Отказ: слишком много порций.");
        }

        if (amount <= 0m)
        {
            Deny(user, feeder, action, "Отказ: количество корма должно быть положительным.");
        }

        if (feeder.Type == FeederType.Portioner && decimal.Truncate(amount) != amount)
        {
            Deny(user, feeder, action, "Отказ: число порций должно быть целым.");
        }

        if (feeder.HopperGrams <= Epsilon)
        {
            Deny(user, feeder, action, "Отказ: бак пуст.");
        }

        var mechanism = _mechanisms.Get(feeder.Type);
        var requested = mechanism.CalculateRequestedGrams(feeder, amount);
        if (requested <= 0m)
        {
            Deny(user, feeder, action, "Отказ: рассчитанная порция должна быть положительной.");
        }

        var active = new ActiveFeeding
        {
            Source = source,
            UserId = user?.Id,
            ScheduleId = scheduleId,
            Origin = origin,
            StartedAt = _state.SimulationTime,
            RequestedGrams = requested
        };

        var startText = feeder.Type == FeederType.Portioner
            ? $"Начата выдача: {amount:0} порц., до {requested:0.###} г. {origin}."
            : $"Начата выдача: цель {requested:0.###} г, скорость {feeder.AugerRateGramsPerSecond:0.###} г/с. {origin}.";

        _journal.Append(user, feeder, action, startText);

        if (mechanism.IsContinuous)
        {
            feeder.ActiveFeeding = active;
            return new FeedingStartResult(
                true,
                false,
                0m,
                false,
                $"Подача корма начата. Цель: {requested:0.###} г.");
        }

        var actual = mechanism.CalculateActualGrams(
            feeder,
            requested,
            alreadyDispensedGrams: 0m,
            feeder.HopperGrams,
            TimeSpan.Zero);

        if (actual > 0m)
        {
            TransferToBowl(feeder, actual, user);
            active.DispensedGrams = actual;
        }

        CompleteFeeding(feeder, active, action, user);
        var isPartial = active.DispensedGrams + Epsilon < active.RequestedGrams;
        var message = isPartial
            ? $"Частичная выдача: {active.DispensedGrams:0.###} г из {active.RequestedGrams:0.###} г."
            : $"Выдача завершена: {active.DispensedGrams:0.###} г.";

        return new FeedingStartResult(true, true, active.DispensedGrams, isPartial, message);
    }

    private void CompleteFeeding(
        Feeder feeder,
        ActiveFeeding active,
        string action,
        User? user)
    {
        if (ReferenceEquals(feeder.ActiveFeeding, active))
        {
            feeder.ActiveFeeding = null;
        }

        var actual = active.DispensedGrams;
        var isPartial = actual + Epsilon < active.RequestedGrams;
        string result;

        if (actual <= Epsilon)
        {
            result = "Выдача завершена без корма: бак пуст.";
        }
        else if (isPartial)
        {
            result =
                $"Частичная выдача: {actual:0.###} г из {active.RequestedGrams:0.###} г " +
                "(корм в баке закончился).";
        }
        else
        {
            result = $"Выдача завершена: {actual:0.###} г.";
        }

        _journal.Append(user, feeder, action, result, actual, active.RequestedGrams,
            actual <= Epsilon ? FeedingOutcome.Failed : isPartial ? FeedingOutcome.Partial : FeedingOutcome.Completed);
    }

    private void TransferToBowl(Feeder feeder, decimal grams, User? user)
    {
        var actual = Math.Min(Math.Max(0m, grams), feeder.HopperGrams);
        if (actual <= 0m)
        {
            return;
        }

        feeder.HopperGrams -= actual;
        feeder.BowlGrams += actual;
        if (feeder.BowlEmptyAnnounced)
        {
            _journal.Append(user, feeder, "Датчик веса", "В миске появился корм.");
            feeder.BowlEmptyAnnounced = false;
        }

        if (feeder.HopperGrams <= Epsilon)
        {
            feeder.HopperGrams = 0m;
            if (!feeder.HopperEmptyAnnounced)
            {
                feeder.HopperEmptyAnnounced = true;
                _journal.Append(user, feeder, LogActions.HopperSensor, "Бак пуст.");
            }
        }
    }

    private User? ResolveUser(Guid? userId)
    {
        return userId is { } id
            ? _state.Users.FirstOrDefault(user => user.Id == id)
            : null;
    }

    private static string ActionFor(FeedingSource source)
    {
        return source == FeedingSource.Manual
            ? LogActions.ManualFeeding
            : LogActions.AutomaticFeeding;
    }

    [DoesNotReturn]
    private void Deny(User? actor, Feeder? feeder, string action, string message)
    {
        _journal.Append(actor, feeder, action, message, feedingOutcome: FeedingOutcome.Failed);
        throw new DomainException(message);
    }
}
