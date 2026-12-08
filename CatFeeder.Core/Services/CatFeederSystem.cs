using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Mechanisms;
using CatFeeder.Core.Models;

namespace CatFeeder.Core.Services;

public sealed class CatFeederSystem
{
    public CatFeederSystem(AppState state, IScheduleFileStore scheduleFileStore)
    {
        State = state;
        State.Users ??= new List<User>();
        State.Feeders ??= new List<Feeder>();
        State.Schedules ??= new List<Schedule>();
        State.Assignments ??= new List<ScheduleAssignment>();
        State.LogEntries ??= new List<LogEntry>();

        Journal = new JournalService(State);
        Accounts = new AccountService(State, Journal);
        Feeders = new FeederService(State, Journal);
        Feeding = new FeedingService(State, Journal, new FeedingMechanismFactory());
        Schedules = new ScheduleService(State, Journal, Feeding, scheduleFileStore);
        Simulation = new SimulationService(State, Schedules, Feeding, Journal);
    }

    public AppState State { get; }

    public JournalService Journal { get; }

    public AccountService Accounts { get; }

    public FeederService Feeders { get; }

    public FeedingService Feeding { get; }

    public ScheduleService Schedules { get; }

    public SimulationService Simulation { get; }

    public int UserCount => State.Users.Count;

    public int FeederCount => State.Feeders.Count;

    public decimal TotalDispensedGrams => Journal.GetTotalDispensedGrams();
}
