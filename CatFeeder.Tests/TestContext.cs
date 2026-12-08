using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Models;
using CatFeeder.Core.Security;
using CatFeeder.Core.Services;
using CatFeeder.Storage;

namespace CatFeeder.Tests;

internal sealed class TestContext
{
    public TestContext(DateTime? start = null, IScheduleFileStore? scheduleFileStore = null)
    {
        State = new AppState
        {
            SimulationTime = start ?? new DateTime(2026, 1, 1, 7, 0, 0),
            SimulationSpeedMultiplier = 60
        };

        var (hash, salt) = PasswordHasher.Create("admin123");
        Admin = new User
        {
            Login = "admin",
            DisplayName = "Администратор",
            Role = UserRole.Administrator,
            PasswordHash = hash,
            PasswordSalt = salt
        };
        State.Users.Add(Admin);

        System = new CatFeederSystem(State, scheduleFileStore ?? new JsonScheduleFileStore());
        Anna = System.Accounts.RegisterOwner(Admin, "anna", "Анна", "anna123");
        Boris = System.Accounts.RegisterOwner(Admin, "boris", "Борис", "boris123");

        AnnaPortioner = System.Feeders.AddFeeder(
            Admin,
            Anna.Id,
            "Дозирующая Анны",
            FeederType.Portioner,
            capacityGrams: 1000m,
            initialHopperGrams: 100m,
            portionGrams: 10m,
            augerRateGramsPerSecond: 2m);

        AnnaAuger = System.Feeders.AddFeeder(
            Admin,
            Anna.Id,
            "Шнековая Анны",
            FeederType.Auger,
            capacityGrams: 1000m,
            initialHopperGrams: 100m,
            portionGrams: 10m,
            augerRateGramsPerSecond: 2m);

        BorisPortioner = System.Feeders.AddFeeder(
            Admin,
            Boris.Id,
            "Дозирующая Бориса",
            FeederType.Portioner,
            capacityGrams: 1000m,
            initialHopperGrams: 100m,
            portionGrams: 10m,
            augerRateGramsPerSecond: 2m);
    }

    public AppState State { get; }

    public CatFeederSystem System { get; }

    public User Admin { get; }

    public User Anna { get; }

    public User Boris { get; }

    public Feeder AnnaPortioner { get; }

    public Feeder AnnaAuger { get; }

    public Feeder BorisPortioner { get; }

    public Schedule CreateSchedule(
        User author,
        string name,
        int cycleDays,
        params ScheduledFeeding[] feedings)
    {
        return System.Schedules.CreateSchedule(author, name, cycleDays, feedings);
    }

    public IReadOnlyList<LogEntry> DispenseCompletions()
    {
        return State.LogEntries.Where(entry => entry.DispensedGrams.HasValue).ToList();
    }

    public int CountLogs(string action)
    {
        return State.LogEntries.Count(entry => entry.Action == action);
    }
}
