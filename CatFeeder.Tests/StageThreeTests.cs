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
}
