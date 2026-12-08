using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.Tests;

public sealed class FeedingTests
{
    [Fact]
    public void PortionerFeedsFullRequestedMass()
    {
        var context = new TestContext();

        var result = context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 2m);

        Assert.True(result.Completed);
        Assert.False(result.IsPartial);
        Assert.Equal(20m, result.ActualGrams);
        Assert.Equal(20m, context.AnnaPortioner.BowlGrams);
        Assert.Equal(80m, context.AnnaPortioner.HopperGrams);
        Assert.Equal(20m, context.System.TotalDispensedGrams);
        var completion = Assert.Single(context.DispenseCompletions());
        Assert.Equal(20m, completion.DispensedGrams);
    }

    [Fact]
    public void PortionerPartiallyFeedsWhenHopperRunsOut()
    {
        var context = new TestContext();
        context.AnnaPortioner.HopperGrams = 15m;

        var result = context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 3m);

        Assert.True(result.Completed);
        Assert.True(result.IsPartial);
        Assert.Equal(15m, result.ActualGrams);
        Assert.Equal(15m, context.AnnaPortioner.BowlGrams);
        Assert.Equal(0m, context.AnnaPortioner.HopperGrams);
        Assert.Equal(15m, context.System.TotalDispensedGrams);
        Assert.Single(context.DispenseCompletions());
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.HopperSensor && entry.Result.Contains("Бак пуст"));
    }

    [Fact]
    public void EmptyHopperFeedingIsRejectedAndLogged()
    {
        var context = new TestContext();
        context.AnnaPortioner.HopperGrams = 0m;
        var logsBefore = context.State.LogEntries.Count;

        var exception = Assert.Throws<DomainException>(() =>
            context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 1m));

        Assert.Contains("бак пуст", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0m, context.AnnaPortioner.BowlGrams);
        Assert.Equal(0m, context.System.TotalDispensedGrams);
        Assert.Empty(context.DispenseCompletions());
        Assert.Equal(logsBefore + 1, context.State.LogEntries.Count);
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ManualFeeding && entry.Result.Contains("бак пуст"));
    }

    [Fact]
    public void AugerFeedsInStepsUntilTarget()
    {
        var context = new TestContext();

        var start = context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, 10m);

        Assert.True(start.Started);
        Assert.False(start.Completed);
        Assert.NotNull(context.AnnaAuger.ActiveFeeding);
        Assert.Equal(FeedingState.Dispensing, context.AnnaAuger.GetFeedingState());

        var busy = Assert.Throws<DomainException>(() =>
            context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, 5m));
        Assert.Contains("уже выполняет", busy.Message, StringComparison.OrdinalIgnoreCase);

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(5));

        Assert.Null(context.AnnaAuger.ActiveFeeding);
        Assert.Equal(90m, context.AnnaAuger.HopperGrams);
        Assert.InRange(context.AnnaAuger.BowlGrams, 9.9m, 10m);
        Assert.Equal(10m, context.System.TotalDispensedGrams);
        var completion = Assert.Single(context.DispenseCompletions());
        Assert.Equal(10m, completion.DispensedGrams);
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ManualFeeding && entry.Result.Contains("уже выполняет"));
    }

    [Fact]
    public void AugerStopsWithPartialMassWhenHopperIsExhausted()
    {
        var context = new TestContext();
        context.AnnaAuger.HopperGrams = 6m;

        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, 10m);
        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(10));

        Assert.Null(context.AnnaAuger.ActiveFeeding);
        Assert.Equal(0m, context.AnnaAuger.HopperGrams);
        Assert.Equal(6m, context.System.TotalDispensedGrams);
        var completion = Assert.Single(context.DispenseCompletions());
        Assert.Equal(6m, completion.DispensedGrams);
        Assert.Contains("Частичная выдача", completion.Result);
    }

    [Fact]
    public void CatEatsFromBowlWithoutIncreasingDispensedCounter()
    {
        var context = new TestContext();
        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 3m);
        var afterFeed = context.AnnaPortioner.BowlGrams;

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(100));

        Assert.True(context.AnnaPortioner.BowlGrams < afterFeed);
        Assert.Equal(25m, context.AnnaPortioner.BowlGrams);
        Assert.Equal(30m, context.System.TotalDispensedGrams);
        Assert.Single(context.DispenseCompletions());
    }

    [Fact]
    public void CatDoesNotEatWhileAugerIsDispensing()
    {
        var context = new TestContext();
        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, 100m);

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(5));

        Assert.NotNull(context.AnnaAuger.ActiveFeeding);
        Assert.Equal(10m, context.AnnaAuger.BowlGrams);
        Assert.Equal(90m, context.AnnaAuger.HopperGrams);
        Assert.Equal(0m, context.System.TotalDispensedGrams);
    }

    [Fact]
    public void BowlEmptySensorIsLoggedOnce()
    {
        var context = new TestContext();
        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 1m);

        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(250));
        context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(50));

        Assert.Equal(0m, context.AnnaPortioner.BowlGrams);
        Assert.Equal(1, context.CountLogs(LogActions.BowlSensor));
        Assert.Equal(10m, context.System.TotalDispensedGrams);
    }

    [Fact]
    public void ReplenishmentChecksOwnershipAndCapacity()
    {
        var context = new TestContext();
        context.AnnaPortioner.HopperGrams = 20m;

        var after = context.System.Feeders.ReplenishHopper(context.Anna, context.AnnaPortioner.Id, 100m);
        Assert.Equal(120m, after);
        Assert.Equal(0m, context.System.TotalDispensedGrams);

        Assert.Throws<DomainException>(() =>
            context.System.Feeders.ReplenishHopper(context.Boris, context.AnnaPortioner.Id, 10m));
        Assert.Throws<DomainException>(() =>
            context.System.Feeders.ReplenishHopper(context.Anna, context.AnnaPortioner.Id, 1000m));
        Assert.Throws<DomainException>(() =>
            context.System.Feeders.ReplenishHopper(context.Anna, context.AnnaPortioner.Id, -1m));

        Assert.Equal(120m, context.AnnaPortioner.HopperGrams);
        Assert.Equal(0m, context.System.TotalDispensedGrams);
    }

    [Fact]
    public void NegativeOrZeroTargetIsRejected()
    {
        var context = new TestContext();

        Assert.Throws<DomainException>(() =>
            context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 0m));
        Assert.Throws<DomainException>(() =>
            context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, -5m));

        Assert.Empty(context.DispenseCompletions());
        Assert.Equal(0m, context.System.TotalDispensedGrams);
    }
}
