using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.Core.Analytics;

/// <summary>Dates are inclusive simulation calendar dates.</summary>
public sealed record AnalyticsFilter(DateOnly From, DateOnly Through, Guid? FeederId = null, Guid? OwnerId = null);

public sealed record DailyDispensing(DateOnly Date, decimal Grams, int Count);

public sealed record DispensingForecast(
    DateOnly BasisFrom, DateOnly BasisThrough, int BasisDays, decimal BasisGrams,
    int BasisCount, decimal DailyAverageGrams, decimal NextSevenDaysGrams);

public sealed record OutcomeCounts(int Completed, int Partial, int Failed, int Unknown);

public sealed record FeederAnalytics(
    Guid FeederId, string Name, Guid OwnerId, decimal TotalGrams, int FeedingCount,
    int ManualCount, int ScheduledCount, OutcomeCounts Outcomes, decimal HopperGrams,
    decimal BowlGrams, decimal AverageGrams, decimal? DailyRateGrams, decimal? DaysUntilEmpty);

public sealed record AnalyticsReport(
    decimal TotalGrams, int FeedingCount, decimal ManualGrams, decimal ScheduledGrams,
    IReadOnlyList<DailyDispensing> Days, DispensingForecast? Forecast)
{
    public OutcomeCounts Outcomes { get; init; } = new(0, 0, 0, 0);
    public int ManualCount { get; init; }
    public int ScheduledCount { get; init; }
    public decimal AverageGrams { get; init; }
    public decimal RemainingHopperGrams { get; init; }
    public decimal RemainingBowlGrams { get; init; }
    public IReadOnlyList<FeederAnalytics> Feeders { get; init; } = Array.Empty<FeederAnalytics>();
    public decimal? EarliestExhaustionDays { get; init; }
}

public static class FeedingAnalytics
{
    private sealed record Event(Guid FeederId, DateOnly Date, decimal Grams, string Action, FeedingOutcome? Outcome);

    public static AnalyticsReport Build(CatFeederSystem system, User actor, AnalyticsFilter filter)
    {
        if (filter.From > filter.Through)
            throw new ArgumentException("Начало периода должно быть раньше окончания.", nameof(filter));

        // Use the stored account's role so a stale or fabricated role cannot broaden access.
        var account = system.State.Users.FirstOrDefault(u => u.Id == actor.Id);
        if (account is null || account.Role is not (UserRole.Owner or UserRole.Administrator))
            throw new UnauthorizedAccessException("Учётная запись не найдена.");

        var feeders = system.Feeders.GetVisibleFeeders(account)
            .Where(f => (!filter.FeederId.HasValue || f.Id == filter.FeederId.Value)
                && (!filter.OwnerId.HasValue || f.OwnerId == filter.OwnerId.Value)).ToList();
        var feederIds = feeders.Select(f => f.Id).ToHashSet();

        // Starts and unclassified messages have no amount or outcome. Old completion
        // records retain their actual mass and count, with an unknown outcome.
        var events = system.State.LogEntries
            .Where(e => e.FeederId is { } id && feederIds.Contains(id)
                && (e.FeedingOutcome.HasValue || e.DispensedGrams.HasValue)
                && (!e.DispensedGrams.HasValue || e.DispensedGrams.Value >= 0m)
                && (e.Action == LogActions.ManualFeeding || e.Action == LogActions.AutomaticFeeding))
            .Select(e => new Event(e.FeederId!.Value, DateOnly.FromDateTime(e.Time),
                e.DispensedGrams ?? 0m, e.Action, e.FeedingOutcome))
            .Where(e => e.Date >= filter.From && e.Date <= filter.Through).ToList();

        var days = events.GroupBy(e => e.Date).OrderBy(g => g.Key)
            .Select(g => new DailyDispensing(g.Key, g.Sum(e => e.Grams), g.Count())).ToList();
        var manual = events.Where(e => e.Action == LogActions.ManualFeeding).Sum(e => e.Grams);
        var scheduled = events.Where(e => e.Action == LogActions.AutomaticFeeding).Sum(e => e.Grams);

        // Seven calendar days ending at the earlier of the filter end and simulation
        // date. Empty days contribute zero. A rate requires positive observed mass.
        var end = DateOnly.FromDateTime(system.State.SimulationTime);
        if (filter.Through < end) end = filter.Through;
        var start = end.DayNumber >= 6 ? end.AddDays(-6) : DateOnly.MinValue;
        if (start < filter.From) start = filter.From;
        var basis = events.Where(e => e.Date >= start && e.Date <= end && e.Grams > 0m).ToList();
        var basisDays = end >= start ? end.DayNumber - start.DayNumber + 1 : 0;
        var basisGrams = basis.Sum(e => e.Grams);
        DispensingForecast? forecast = null;
        if (basisGrams > 0m && basisDays > 0)
        {
            var average = basisGrams / basisDays;
            forecast = new DispensingForecast(start, end, basisDays, basisGrams, basis.Count, average, average * 7);
        }

        var comparisons = feeders.Select(f =>
        {
            var entries = events.Where(e => e.FeederId == f.Id).ToList();
            var grams = entries.Sum(e => e.Grams);
            var rateGrams = basis.Where(e => e.FeederId == f.Id).Sum(e => e.Grams);
            decimal? rate = rateGrams > 0m && basisDays > 0 ? rateGrams / basisDays : null;
            decimal? remainingDays = f.HopperGrams <= 0m ? 0m : rate is > 0m ? f.HopperGrams / rate.Value : null;
            return new FeederAnalytics(f.Id, f.Name, f.OwnerId, grams, entries.Count,
                entries.Count(e => e.Action == LogActions.ManualFeeding),
                entries.Count(e => e.Action == LogActions.AutomaticFeeding), CountOutcomes(entries),
                f.HopperGrams, f.BowlGrams, Average(entries), rate, remainingDays);
        }).ToList();
        var knownDays = comparisons.Where(f => f.DaysUntilEmpty.HasValue).Select(f => f.DaysUntilEmpty!.Value).ToList();

        return new AnalyticsReport(manual + scheduled, events.Count, manual, scheduled, days, forecast)
        {
            Outcomes = CountOutcomes(events),
            ManualCount = events.Count(e => e.Action == LogActions.ManualFeeding),
            ScheduledCount = events.Count(e => e.Action == LogActions.AutomaticFeeding),
            AverageGrams = Average(events),
            RemainingHopperGrams = feeders.Sum(f => f.HopperGrams),
            RemainingBowlGrams = feeders.Sum(f => f.BowlGrams),
            Feeders = comparisons,
            EarliestExhaustionDays = knownDays.Count > 0 ? knownDays.Min() : null
        };
    }

    private static OutcomeCounts CountOutcomes(IReadOnlyCollection<Event> events)
    {
        var completed = events.Count(e => e.Outcome == FeedingOutcome.Completed);
        var partial = events.Count(e => e.Outcome == FeedingOutcome.Partial);
        var failed = events.Count(e => e.Outcome == FeedingOutcome.Failed);
        return new OutcomeCounts(completed, partial, failed, events.Count - completed - partial - failed);
    }

    // Mean mass per feeding that actually delivered food.
    private static decimal Average(IReadOnlyCollection<Event> events)
    {
        var positive = events.Where(e => e.Grams > 0m).ToList();
        return positive.Count > 0 ? positive.Sum(e => e.Grams) / positive.Count : 0m;
    }
}
