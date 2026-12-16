using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
namespace CatFeeder.Tests;
public sealed class StageThreeTests
{
    [Fact]
    public void UnassignChecksOwnershipAndStopsScheduling()
    {
        var c = new TestContext();
        var schedule = c.CreateSchedule(c.Anna, "Тест", 1, new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 10 });
        c.System.Schedules.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        Assert.Throws<DomainException>(() => c.System.Schedules.UnassignSchedule(c.Boris, c.AnnaPortioner.Id));
        Assert.Throws<DomainException>(() => c.System.Schedules.UnassignSchedule(c.Admin, c.AnnaPortioner.Id));
        c.System.Schedules.UnassignSchedule(c.Anna, c.AnnaPortioner.Id);
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(2));
        Assert.Empty(c.DispenseCompletions());
    }
    [Fact]
    public void NextFeedingCrossesMidnight()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 23, 50, 0));
        var schedule = c.CreateSchedule(c.Anna, "Два дня", 2, new ScheduledFeeding { Day = 2, Time = new TimeOnly(0, 5), Portions = 1, TargetGrams = 10 });
        c.System.Schedules.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        Assert.Equal(new DateTime(2026, 1, 2, 0, 5, 0), c.System.Schedules.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
    }

    [Fact]
    public void PauseIsRestrictedAndSurvivesRestart()
    {
        var c = new TestContext();
        var clock = c.System.Simulation;
        var start = c.State.SimulationTime;
        Assert.Throws<DomainException>(() => clock.SetPaused(c.Anna, true));
        clock.SetPaused(c.Admin, true);
        clock.AdvanceRealTime(TimeSpan.FromSeconds(5));
        Assert.Equal(start, c.State.SimulationTime);
        var path = Path.GetTempFileName();
        try
        {
            var storage = new Storage.JsonStateStorage();
            storage.Save(c.State, path);
            var restored = new CatFeederSystem(storage.Load(path), new Storage.JsonScheduleFileStore());
            Assert.True(restored.State.SimulationPaused);
            restored.Simulation.SetPaused(c.Admin, false);
            restored.Feeders.SetSimulationSpeed(c.Admin, 720);
            restored.Simulation.AdvanceRealTime(TimeSpan.FromSeconds(5));
            Assert.Equal(start.AddHours(1), restored.State.SimulationTime);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ShorteningCycleIsAtomicAndDoesNotReplayMidnight()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 23, 59, 59));
        var service = c.System.Schedules;
        var id = c.AnnaPortioner.Id;
        var entry = new ScheduledFeeding { Day = 2, Time = TimeOnly.MinValue, Portions = 1, TargetGrams = 25 };
        var schedule = c.CreateSchedule(c.Anna, "Ночь", 2, entry);
        service.AssignSchedule(c.Anna, schedule.Id, new[] { id });
        c.System.Simulation.StepOneSecond();
        Assert.Equal(2, service.GetCycleDay(id));
        Assert.Throws<DomainException>(() => service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { entry }));
        Assert.Equal(2, schedule.CycleDays);
        Assert.Equal(2, schedule.Feedings.Single().Day);
        entry.Day = 1;
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { entry });
        service.ProcessDueEvents(c.State.SimulationTime.AddSeconds(-1), c.State.SimulationTime);
        Assert.Single(c.DispenseCompletions());
        Assert.Equal(1, service.GetCycleDay(id));
        Assert.Equal(c.State.SimulationTime.AddDays(1), service.GetNextFeeding(id)!.Value.Time);
    }

    [Fact]
    public void LargePortionCountImportsButExcessMassDoesNotChangeCollection()
    {
        var c = new TestContext();
        var path = Path.GetTempFileName();
        try
        {
            var data = new Core.Abstractions.ScheduleFileData { Name = "Импорт", CycleDays = 1 };
            data.Feedings.Add(new ScheduledFeeding { Day = 1, Portions = 10001, TargetGrams = 20 });
            var store = new Storage.JsonScheduleFileStore();
            store.Write(path, data);
            var saved = c.System.Schedules.ImportSchedule(c.Anna, path);
            Assert.Equal(10001, saved.Feedings.Single().Portions);
            data.Feedings[0].TargetGrams = 100001;
            store.Write(path, data);
            Assert.Throws<DomainException>(() => c.System.Schedules.ImportSchedule(c.Anna, path));
            Assert.Same(saved, Assert.Single(c.State.Schedules));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LastAugerStepTransfersExactMassBeforeCatEats()
    {
        var c = new TestContext();
        var feeder = c.AnnaAuger;
        feeder.HopperGrams = 1.125m;
        c.System.Feeding.StartManualFeeding(c.Anna, feeder.Id, 10);
        c.System.Simulation.StepOneSecond();
        Assert.Equal(1.125m, feeder.BowlGrams);
        Assert.Equal(0m, feeder.HopperGrams);
        c.System.Simulation.StepOneSecond();
        Assert.Equal(1.075m, feeder.BowlGrams);
        Assert.Equal(1.125m, c.System.TotalDispensedGrams);
    }

    [Fact]
    public void FailedSaveLeavesOriginalIntact()
    {
        var c = new TestContext();
        var path = Path.GetTempFileName();
        try
        {
            var storage = new Storage.JsonStateStorage();
            storage.Save(c.State, path);
            var original = File.ReadAllText(path);
            using var locked = File.Open(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None);
            c.State.SimulationTime = c.State.SimulationTime.AddHours(1);
            Assert.Throws<Storage.StateStorageException>(() => storage.Save(c.State, path));
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); File.Delete(path + ".tmp"); }
    }
}
