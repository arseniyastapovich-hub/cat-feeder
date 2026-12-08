using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.Tests;

public sealed class ScheduleTests
{
    [Fact]
    public void DuplicateTimesAreRejected()
    {
        var context = new TestContext();

        var exception = Assert.Throws<DomainException>(() =>
            context.CreateSchedule(
                context.Anna,
                "Дубликат",
                1,
                new ScheduledFeeding
                {
                    Day = 1,
                    Time = new TimeOnly(8, 0),
                    Portions = 1,
                    TargetGrams = 10m
                },
                new ScheduledFeeding
                {
                    Day = 1,
                    Time = new TimeOnly(8, 0),
                    Portions = 2,
                    TargetGrams = 20m
                }));

        Assert.Contains("повторяется", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(context.State.Schedules);
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ScheduleCreated && entry.Result.Contains("повторяется"));
    }

    [Fact]
    public void NewAssignmentReplacesPrevious()
    {
        var context = new TestContext();
        var first = context.CreateSchedule(
            context.Anna,
            "Первое",
            1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 10m });
        var second = context.CreateSchedule(
            context.Anna,
            "Второе",
            1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(9, 0), Portions = 1, TargetGrams = 10m });

        context.System.Schedules.AssignSchedule(context.Anna, first.Id, new[] { context.AnnaPortioner.Id });
        context.System.Schedules.AssignSchedule(
            context.Anna,
            second.Id,
            new[] { context.AnnaPortioner.Id, context.AnnaAuger.Id });

        var assignment = Assert.Single(
            context.State.Assignments.Where(item => item.FeederId == context.AnnaPortioner.Id));
        Assert.Equal(second.Id, assignment.ScheduleId);
        Assert.Equal(2, context.State.Assignments.Count);
        Assert.Equal(2, context.System.Schedules.GetAssignedFeederCount(second.Id));
    }

    [Fact]
    public void AccelerationRunsAllDueEventsExactlyOnce()
    {
        var context = new TestContext();
        var schedule = context.CreateSchedule(
            context.Anna,
            "Ускоренное",
            1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 2, TargetGrams = 20m },
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 5), Portions = 1, TargetGrams = 10m },
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(18, 0), Portions = 5, TargetGrams = 50m });
        context.System.Schedules.AssignSchedule(context.Anna, schedule.Id, new[] { context.AnnaPortioner.Id });

        context.State.SimulationSpeedMultiplier = 720;
        context.System.Simulation.AdvanceRealTime(TimeSpan.FromSeconds(5.5));

        var automaticCompletions = context.DispenseCompletions()
            .Where(entry => entry.Action == LogActions.AutomaticFeeding)
            .ToList();
        Assert.Equal(2, automaticCompletions.Count);
        Assert.Equal(30m, context.System.TotalDispensedGrams);

        context.System.Simulation.AdvanceRealTime(TimeSpan.FromSeconds(5));

        automaticCompletions = context.DispenseCompletions()
            .Where(entry => entry.Action == LogActions.AutomaticFeeding)
            .ToList();
        Assert.Equal(2, automaticCompletions.Count);
        Assert.Equal(30m, context.System.TotalDispensedGrams);
    }

    [Fact]
    public void TwoDayCycleRunsEveryDayAndDoesNotRepeatCycleEvents()
    {
        var context = new TestContext();
        var schedule = context.CreateSchedule(
            context.Anna,
            "Два дня",
            2,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 10m },
            new ScheduledFeeding { Day = 2, Time = new TimeOnly(9, 0), Portions = 1, TargetGrams = 10m });
        context.System.Schedules.AssignSchedule(context.Anna, schedule.Id, new[] { context.AnnaPortioner.Id });

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(27));

        var completions = context.DispenseCompletions()
            .Where(entry => entry.Action == LogActions.AutomaticFeeding)
            .ToList();
        Assert.Equal(2, completions.Count);

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(48));

        completions = context.DispenseCompletions()
            .Where(entry => entry.Action == LogActions.AutomaticFeeding)
            .ToList();
        Assert.Equal(4, completions.Count);
    }

    [Fact]
    public void BusyFeederRejectsScheduledFeedingAndStillMarksEventDone()
    {
        var context = new TestContext();
        context.AnnaAuger.HopperGrams = 900m;
        var schedule = context.CreateSchedule(
            context.Anna,
            "Конфликт",
            1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(7, 1), Portions = 2, TargetGrams = 20m });
        context.System.Schedules.AssignSchedule(context.Anna, schedule.Id, new[] { context.AnnaAuger.Id });
        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, 1000m);

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(61));

        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.AutomaticFeeding && entry.Result.Contains("уже выполняет"));
        var assignment = Assert.Single(context.State.Assignments);
        Assert.Single(assignment.CompletedEventKeys);

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(2));
        var rejected = context.State.LogEntries.Count(entry =>
            entry.Action == LogActions.AutomaticFeeding && entry.Result.Contains("уже выполняет"));
        Assert.Equal(1, rejected);
    }
}
