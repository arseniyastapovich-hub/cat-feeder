using CatFeeder.Core.Models;

namespace CatFeeder.Tests;

public sealed class UpcomingFeedingsTests
{
    [Fact]
    public void ForecastOrdersOccurrencesAndSkipsCompletedEntriesInCurrentCycle()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 7, 59, 59));
        var schedule = c.CreateSchedule(c.Anna, "День", 1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 10 },
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(12, 0), Portions = 1, TargetGrams = 10 });
        c.System.Schedules.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.StepOneSecond();

        var forecast = c.System.Schedules.GetUpcomingFeedings(c.AnnaPortioner.Id, 3);
        Assert.Equal(new[]
        {
            new DateTime(2026, 1, 1, 12, 0, 0),
            new DateTime(2026, 1, 2, 8, 0, 0),
            new DateTime(2026, 1, 2, 12, 0, 0)
        }, forecast.Select(item => item.Time));
        Assert.Equal(forecast[0].Time, c.System.Schedules.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
    }

    [Fact]
    public void ForecastWithoutAssignmentOrWithZeroLimitIsEmpty()
    {
        var c = new TestContext();
        Assert.Empty(c.System.Schedules.GetUpcomingFeedings(c.AnnaPortioner.Id, 5));
        Assert.Empty(c.System.Schedules.GetUpcomingFeedings(c.AnnaPortioner.Id, 0));
    }
}
