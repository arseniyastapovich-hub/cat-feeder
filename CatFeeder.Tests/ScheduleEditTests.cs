using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.Storage;
using System.Globalization;

namespace CatFeeder.Tests;

public sealed class ScheduleEditTests
{
    private static ScheduledFeeding Entry(int hour, int day = 1) => new()
    {
        Day = day, Time = new TimeOnly(hour, 0), Portions = 1, TargetGrams = 10
    };

    [Fact]
    public void ReusingAnOldTimeDoesNotSuppressAnIndependentEntry()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 7, 59, 59));
        var service = c.System.Schedules;
        var schedule = c.CreateSchedule(c.Anna, "День", 1, Entry(8));
        service.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.StepOneSecond();
        var moved = schedule.Feedings.Single().Clone();
        moved.Time = new TimeOnly(12, 0);
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { moved });
        moved.Time = new TimeOnly(14, 0);
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { moved, Entry(12) });
        Assert.Equal(new DateTime(2026, 1, 1, 12, 0, 0), service.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(6));
        Assert.Equal(20m, c.System.TotalDispensedGrams);
        Assert.Equal(new DateTime(2026, 1, 2, 12, 0, 0), service.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(24));
        Assert.Equal(40m, c.System.TotalDispensedGrams);
    }

    [Fact]
    public void DeletingCompletedEntryAllowsNewEntryAtTheSameTimeOnFollowingDay()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 7, 59, 59));
        var service = c.System.Schedules;
        var schedule = c.CreateSchedule(c.Anna, "День", 1, Entry(8));
        service.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.StepOneSecond();
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { Entry(8), Entry(9) });
        Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), service.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(25));
        Assert.Equal(40m, c.System.TotalDispensedGrams);
    }

    [Fact]
    public void MovingSeveralCompletedEntriesKeepsOnlyTheirOwnCompletions()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 7, 59, 59));
        var service = c.System.Schedules;
        var schedule = c.CreateSchedule(c.Anna, "День", 1, Entry(8), Entry(9));
        service.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        var entries = schedule.Feedings.Select(item => item.Clone()).ToArray();
        entries[0].Time = new TimeOnly(12, 0);
        entries[1].Time = new TimeOnly(13, 0);
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, entries.Append(Entry(10)));
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(4));
        Assert.Equal(30m, c.System.TotalDispensedGrams);
        Assert.Equal(new DateTime(2026, 1, 2, 10, 0, 0), service.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
    }

    [Fact]
    public void CycleLengthChangesAcrossMidnightAndRestartsCorrectly()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 22, 59, 59));
        var service = c.System.Schedules;
        var schedule = c.CreateSchedule(c.Anna, "Ночь", 2, Entry(23), Entry(1, 2));
        service.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.StepOneSecond();
        var first = schedule.Feedings[0].Clone();
        first.Time = new TimeOnly(23, 30);
        service.UpdateSchedule(c.Anna, schedule.Id, "Ночь", 1, new[] { first });
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(1));
        Assert.Equal(new DateTime(2026, 1, 2), c.State.SimulationTime);
        service.UpdateSchedule(c.Anna, schedule.Id, "Ночь", 2, new[] { first, Entry(1, 2) });
        Assert.Equal(2, service.GetCycleDay(c.AnnaPortioner.Id));
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(3));
        Assert.Equal(20m, c.System.TotalDispensedGrams);
        Assert.Equal(new DateTime(2026, 1, 3, 23, 30, 0), service.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
    }

    [Fact]
    public void LegacyTimestampKeysMigrateBeforeEditingAndSurviveReload()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 7, 59, 59));
        var service = c.System.Schedules;
        var schedule = c.CreateSchedule(c.Anna, "День", 1, Entry(8));
        service.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.StepOneSecond();
        var keys = c.State.Assignments.Single().CompletedEventKeys;
        keys.Clear();
        keys.Add(c.State.SimulationTime.Ticks.ToString(CultureInfo.InvariantCulture));
        var moved = schedule.Feedings.Single().Clone();
        moved.Time = new TimeOnly(12, 0);
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { moved });
        moved.Time = new TimeOnly(14, 0);
        service.UpdateSchedule(c.Anna, schedule.Id, "День", 1, new[] { moved, Entry(12) });
        var path = Path.GetTempFileName();
        try
        {
            var storage = new JsonStateStorage();
            storage.Save(c.State, path);
            var restored = new CatFeederSystem(storage.Load(path), new JsonScheduleFileStore());
            restored.Simulation.AdvanceSimulation(TimeSpan.FromHours(6));
            Assert.Equal(20m, restored.TotalDispensedGrams);
        }
        finally { File.Delete(path); }
    }
}
