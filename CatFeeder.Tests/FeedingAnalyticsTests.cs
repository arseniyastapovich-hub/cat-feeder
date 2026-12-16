using CatFeeder.Core.Analytics;
using CatFeeder.Core.Models;

namespace CatFeeder.Tests;

public sealed class FeedingAnalyticsTests
{
    private static void Add(TestContext context, Feeder feeder, DateTime time, string action, decimal? grams)
    {
        context.State.LogEntries.Add(new LogEntry
        {
            Time = time, FeederId = feeder.Id, Action = action, DispensedGrams = grams
        });
    }

    [Fact]
    public void ReportsActualCompletionsOnlyAndHonorsInclusiveFilters()
    {
        var c = new TestContext(new DateTime(2026, 1, 7, 12, 0, 0));
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 1), LogActions.ManualFeeding, 10m);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 7, 23, 0, 0), LogActions.AutomaticFeeding, 15m);
        Add(c, c.AnnaAuger, new DateTime(2026, 1, 4), LogActions.ManualFeeding, 20m);
        Add(c, c.BorisPortioner, new DateTime(2026, 1, 4), LogActions.ManualFeeding, 50m);
        Add(c, c.AnnaPortioner, new DateTime(2025, 12, 31), LogActions.ManualFeeding, 100m);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 3), LogActions.ManualFeeding, null);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 3), LogActions.ManualFeeding, 0m);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 3), LogActions.Replenish, 500m);
        var filter = new AnalyticsFilter(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 7));
        var all = FeedingAnalytics.Build(c.System, c.Admin, filter);
        Assert.Equal(95m, all.TotalGrams);
        Assert.Equal(5, all.FeedingCount);
        Assert.Equal(5, all.Outcomes.Unknown);
        Assert.Equal(80m, all.ManualGrams);
        Assert.Equal(15m, all.ScheduledGrams);
        var own = FeedingAnalytics.Build(c.System, c.Anna, filter);
        Assert.Equal(45m, own.TotalGrams);
        Assert.Equal(4, own.FeedingCount);
        var selected = FeedingAnalytics.Build(c.System, c.Admin, filter with { FeederId = c.AnnaPortioner.Id, OwnerId = c.Anna.Id });
        Assert.Equal(25m, selected.TotalGrams);
        Assert.Equal(3, selected.Days.Count);
        Assert.Equal(0m, FeedingAnalytics.Build(c.System, c.Anna, filter with { OwnerId = c.Boris.Id }).TotalGrams);
        Assert.Equal(0m, FeedingAnalytics.Build(c.System, c.Anna, filter with { FeederId = c.BorisPortioner.Id }).TotalGrams);
    }

    [Fact]
    public void ForecastUsesTrailingSelectedCalendarDaysIncludingEmptyDays()
    {
        var c = new TestContext(new DateTime(2026, 1, 10, 12, 0, 0));
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 2), LogActions.ManualFeeding, 500m);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 4), LogActions.ManualFeeding, 35m);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 10), LogActions.AutomaticFeeding, 35m);
        Add(c, c.AnnaPortioner, new DateTime(2026, 1, 11), LogActions.ManualFeeding, 900m);
        var filter = new AnalyticsFilter(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 15));
        var f = Assert.IsType<DispensingForecast>(FeedingAnalytics.Build(c.System, c.Anna, filter).Forecast);
        Assert.Equal(new DateOnly(2026, 1, 4), f.BasisFrom);
        Assert.Equal(new DateOnly(2026, 1, 10), f.BasisThrough);
        Assert.Equal(7, f.BasisDays);
        Assert.Equal(70m, f.BasisGrams);
        Assert.Equal(10m, f.DailyAverageGrams);
        Assert.Equal(70m, f.NextSevenDaysGrams);
        Assert.Null(FeedingAnalytics.Build(c.System, c.Anna, filter with { From = new DateOnly(2026, 1, 11) }).Forecast);
        var shortBasis = Assert.IsType<DispensingForecast>(FeedingAnalytics.Build(c.System, c.Anna,
            filter with { From = new DateOnly(2026, 1, 9) }).Forecast);
        Assert.Equal(2, shortBasis.BasisDays);
        Assert.Equal(122.5m, shortBasis.NextSevenDaysGrams);
    }

    [Fact]
    public void StoredRoleControlsAccessAndInvalidPeriodsAreRejected()
    {
        var c = new TestContext();
        Add(c, c.BorisPortioner, c.State.SimulationTime, LogActions.ManualFeeding, 50m);
        var forged = new User { Id = c.Anna.Id, Role = UserRole.Administrator };
        var date = DateOnly.FromDateTime(c.State.SimulationTime);
        Assert.Equal(0m, FeedingAnalytics.Build(c.System, forged, new AnalyticsFilter(date, date)).TotalGrams);
        Assert.Throws<UnauthorizedAccessException>(() =>
            FeedingAnalytics.Build(c.System, new User(), new AnalyticsFilter(date, date)));
        Assert.Throws<ArgumentException>(() =>
            FeedingAnalytics.Build(c.System, c.Admin, new AnalyticsFilter(date.AddDays(1), date)));
    }

    [Fact]
    public void RealPartialFeedingIsCountedOnce()
    {
        var c = new TestContext();
        c.System.Feeding.StartManualFeeding(c.Anna, c.AnnaPortioner.Id, 12m);
        var date = DateOnly.FromDateTime(c.State.SimulationTime);
        var report = FeedingAnalytics.Build(c.System, c.Anna, new AnalyticsFilter(date, date));
        Assert.Equal(100m, report.TotalGrams);
        Assert.Equal(1, report.FeedingCount);
        Assert.Equal(1, report.Outcomes.Partial);
        Assert.Equal(0, report.Outcomes.Completed);
    }

    [Fact]
    public void SeparatesOutcomesSourcesAndLegacyRecords()
    {
        var c = new TestContext(new DateTime(2026, 1, 7, 12, 0, 0));
        var time = c.State.SimulationTime;
        void AddOutcome(Feeder feeder, string action, decimal? grams, FeedingOutcome? outcome)
        {
            c.State.LogEntries.Add(new LogEntry
            {
                Time = time, FeederId = feeder.Id, Action = action,
                DispensedGrams = grams, FeedingOutcome = outcome
            });
        }
        AddOutcome(c.AnnaPortioner, LogActions.ManualFeeding, 20m, FeedingOutcome.Completed);
        AddOutcome(c.AnnaPortioner, LogActions.AutomaticFeeding, 10m, FeedingOutcome.Partial);
        AddOutcome(c.AnnaPortioner, LogActions.ManualFeeding, null, FeedingOutcome.Failed);
        AddOutcome(c.AnnaAuger, LogActions.AutomaticFeeding, 5m, null);
        AddOutcome(c.AnnaAuger, LogActions.AutomaticFeeding, 0m, null);
        AddOutcome(c.BorisPortioner, LogActions.ManualFeeding, 90m, FeedingOutcome.Completed);
        AddOutcome(c.AnnaPortioner, LogActions.ManualFeeding, null, null);
        AddOutcome(c.AnnaPortioner, LogActions.Replenish, 500m, null);
        var date = DateOnly.FromDateTime(time);
        var report = FeedingAnalytics.Build(c.System, c.Anna, new AnalyticsFilter(date.AddDays(-6), date));
        Assert.Equal(35m, report.TotalGrams);
        Assert.Equal(5, report.FeedingCount);
        Assert.Equal(new OutcomeCounts(1, 1, 1, 2), report.Outcomes);
        Assert.Equal(2, report.ManualCount);
        Assert.Equal(3, report.ScheduledCount);
        Assert.Equal(35m / 3, report.AverageGrams);
        Assert.Equal(200m, report.RemainingHopperGrams);
        Assert.Equal(2, report.Feeders.Count);
        var portioner = Assert.Single(report.Feeders.Where(f => f.FeederId == c.AnnaPortioner.Id));
        Assert.Equal(30m / 7, portioner.DailyRateGrams);
        Assert.Equal(100m / (30m / 7), portioner.DaysUntilEmpty);
        Assert.Equal(portioner.DaysUntilEmpty, report.EarliestExhaustionDays);
    }

    [Fact]
    public void EmptyAndUnobservedHoppersHaveDistinctForecasts()
    {
        var c = new TestContext();
        c.AnnaPortioner.HopperGrams = 0m;
        var date = DateOnly.FromDateTime(c.State.SimulationTime);
        var report = FeedingAnalytics.Build(c.System, c.Anna, new AnalyticsFilter(date, date));
        Assert.Null(report.Forecast);
        Assert.Equal(0m, report.EarliestExhaustionDays);
        Assert.Null(Assert.Single(report.Feeders.Where(f => f.FeederId == c.AnnaAuger.Id)).DaysUntilEmpty);
        Assert.Null(FeedingAnalytics.Build(c.System, c.Boris, new AnalyticsFilter(date, date)).EarliestExhaustionDays);
    }
}
