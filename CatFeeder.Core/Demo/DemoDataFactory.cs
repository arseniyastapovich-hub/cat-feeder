using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Models;
using CatFeeder.Core.Security;
using CatFeeder.Core.Services;

namespace CatFeeder.Core.Demo;

public static class DemoDataFactory
{
    public const string AdminLogin = "admin";
    public const string AdminPassword = "admin123";
    public const string AnnaLogin = "anna";
    public const string AnnaPassword = "anna123";
    public const string BorisLogin = "boris";
    public const string BorisPassword = "boris123";

    public static CatFeederSystem Create(IScheduleFileStore scheduleFileStore)
    {
        var start = DateTime.Today.AddHours(7).AddMinutes(30);
        var state = new AppState
        {
            SimulationTime = start.Date.AddDays(-3).AddHours(7),
            IsDemonstration = true,
            SimulationSpeedMultiplier = 60
        };

        var (adminHash, adminSalt) = PasswordHasher.Create(AdminPassword);
        var admin = new User
        {
            Login = AdminLogin,
            DisplayName = "Администратор",
            Role = UserRole.Administrator,
            PasswordHash = adminHash,
            PasswordSalt = adminSalt
        };
        state.Users.Add(admin);

        var system = new CatFeederSystem(state, scheduleFileStore);
        system.Journal.Append(
            admin,
            null,
            LogActions.System,
            "Созданы демонстрационные данные. Время симуляции: " + start.ToString("dd.MM.yyyy HH:mm") + ".");

        var anna = system.Accounts.RegisterOwner(admin, AnnaLogin, "Анна", AnnaPassword);
        var boris = system.Accounts.RegisterOwner(admin, BorisLogin, "Борис", BorisPassword);

        var kitchen = system.Feeders.AddFeeder(
            admin,
            anna.Id,
            "Кухня — дозатор",
            FeederType.Portioner,
            capacityGrams: 1200m,
            initialHopperGrams: 700m,
            portionGrams: 12m,
            augerRateGramsPerSecond: 2m);

        var hallway = system.Feeders.AddFeeder(
            admin,
            anna.Id,
            "Прихожая — шнек",
            FeederType.Auger,
            capacityGrams: 900m,
            initialHopperGrams: 500m,
            portionGrams: 10m,
            augerRateGramsPerSecond: 4m);

        var dacha = system.Feeders.AddFeeder(
            admin,
            boris.Id,
            "Дача — дозатор",
            FeederType.Portioner,
            capacityGrams: 1000m,
            initialHopperGrams: 450m,
            portionGrams: 14m,
            augerRateGramsPerSecond: 2m);

        system.Feeders.SetLabels(anna, kitchen.Id, new[] { "кухня", "Барсик" });
        system.Feeders.SetLabels(anna, hallway.Id, new[] { "прихожая", "резерв" });
        system.Feeders.SetLabels(boris, dacha.Id, new[] { "дача" });

        var schedule = system.Schedules.CreateSchedule(
            anna,
            "Демо: утро и вечер",
            cycleDays: 1,
            new[]
            {
                new ScheduledFeeding
                {
                    Day = 1,
                    Time = new TimeOnly(8, 0),
                    Portions = 2,
                    TargetGrams = 25m
                },
                new ScheduledFeeding
                {
                    Day = 1,
                    Time = new TimeOnly(8, 5),
                    Portions = 1,
                    TargetGrams = 15m
                },
                new ScheduledFeeding
                {
                    Day = 1,
                    Time = new TimeOnly(18, 0),
                    Portions = 3,
                    TargetGrams = 35m
                }
            });

        system.Schedules.AssignSchedule(anna, schedule.Id, new[] { kitchen.Id, hallway.Id });

        var borisSchedule = system.Schedules.CreateSchedule(boris, "Демо: дача", 1, new[]
        {
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 5, TargetGrams = 25 },
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(18, 0), Portions = 5, TargetGrams = 25 }
        });
        system.Schedules.AssignSchedule(boris, borisSchedule.Id, new[] { dacha.Id });

        // История создаётся только для нового демонстрационного состояния через симуляцию.
        for (int day = 0; day < 3; day++)
        {
            system.Simulation.AdvanceSimulation(TimeSpan.FromHours(5));
            system.Feeding.StartManualFeeding(anna, kitchen.Id, 1);
            system.Simulation.AdvanceSimulation(TimeSpan.FromHours(19));
        }
        system.Simulation.AdvanceSimulation(TimeSpan.FromMinutes(15));
        system.Feeding.StartManualFeeding(anna, kitchen.Id, 1);
        system.Simulation.AdvanceSimulation(TimeSpan.FromMinutes(15));
        if (kitchen.HopperGrams < 700) system.Feeders.ReplenishHopper(anna, kitchen.Id, 700 - kitchen.HopperGrams);
        if (hallway.HopperGrams < 500) system.Feeders.ReplenishHopper(anna, hallway.Id, 500 - hallway.HopperGrams);

        return system;
    }
}
