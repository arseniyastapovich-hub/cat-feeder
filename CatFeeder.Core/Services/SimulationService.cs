using CatFeeder.Core.Models;

namespace CatFeeder.Core.Services;

public sealed class SimulationService
{
    public const decimal CatConsumptionGramsPerSecond = 0.05m;

    private const decimal Epsilon = 0.0001m;

    private readonly AppState _state;
    private readonly ScheduleService _schedules;
    private readonly FeedingService _feeding;
    private readonly JournalService _journal;

    private double _fractionalSeconds;

    public SimulationService(
        AppState state,
        ScheduleService schedules,
        FeedingService feeding,
        JournalService journal)
    {
        _state = state;
        _schedules = schedules;
        _feeding = feeding;
        _journal = journal;
    }

    public void SetPaused(User actor, bool paused)
    {
        if (actor.Role != UserRole.Administrator)
        {
            const string message = "Управлять паузой может только администратор.";
            _journal.Append(actor, null, LogActions.AccessDenied, message);
            throw new DomainException(message);
        }

        _state.SimulationPaused = paused;
        _journal.Append(actor, null, LogActions.ChangeSpeed,
            paused ? "Симуляция приостановлена." : "Симуляция продолжена.");
    }

    public void AdvanceRealTime(TimeSpan realElapsed)
    {
        if (_state.SimulationPaused || realElapsed <= TimeSpan.Zero)
        {
            return;
        }

        var multiplier = Math.Max(1, _state.SimulationSpeedMultiplier);
        var simulationSeconds = realElapsed.TotalSeconds * multiplier + _fractionalSeconds;
        var wholeSeconds = (long)Math.Floor(simulationSeconds);
        _fractionalSeconds = simulationSeconds - wholeSeconds;

        if (wholeSeconds <= 0)
        {
            return;
        }

        for (var i = 0L; i < wholeSeconds; i++)
        {
            StepOneSecond();
        }
    }

    public void AdvanceSimulation(TimeSpan simulationDelta)
    {
        if (_state.SimulationPaused || simulationDelta <= TimeSpan.Zero)
        {
            return;
        }

        var wholeSeconds = (long)Math.Floor(simulationDelta.TotalSeconds);
        for (var i = 0L; i < wholeSeconds; i++)
        {
            StepOneSecond();
        }
    }

    public void StepOneSecond()
    {
        if (_state.SimulationPaused || _state.SimulationTime >= DateTime.MaxValue.AddSeconds(-1))
        {
            return;
        }

        var previous = _state.SimulationTime;
        _state.SimulationTime = previous.AddSeconds(1);

        _schedules.ProcessDueEvents(previous, _state.SimulationTime);
        LetCatsEat();
        _feeding.AdvanceActiveFeedings(TimeSpan.FromSeconds(1));
    }

    private void LetCatsEat()
    {
        foreach (var feeder in _state.Feeders)
        {
            if (feeder.ActiveFeeding is not null)
            {
                continue;
            }

            if (feeder.BowlGrams <= Epsilon)
            {
                feeder.BowlGrams = 0m;
                AnnounceEmptyBowl(feeder);
                continue;
            }

            feeder.BowlGrams -= Math.Min(feeder.BowlGrams, CatConsumptionGramsPerSecond);
            if (feeder.BowlGrams <= Epsilon)
            {
                feeder.BowlGrams = 0m;
                AnnounceEmptyBowl(feeder);
            }
        }
    }

    private void AnnounceEmptyBowl(Feeder feeder)
    {
        if (feeder.BowlEmptyAnnounced)
        {
            return;
        }

        feeder.BowlEmptyAnnounced = true;
        var owner = _state.Users.FirstOrDefault(user => user.Id == feeder.OwnerId);
        _journal.Append(owner, feeder, LogActions.BowlSensor, "Миска опустела.");
    }
}
