using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.Storage;

namespace CatFeeder.Tests;

public sealed class FeedingOutcomeTests
{
    [Fact]
    public void PartialAndFailedFeedingsHaveStructuredOutcomesAfterReload()
    {
        var c = new TestContext();
        c.AnnaPortioner.HopperGrams = 15;
        c.System.Feeding.StartManualFeeding(c.Anna, c.AnnaPortioner.Id, 2);
        Assert.Throws<DomainException>(() => c.System.Feeding.StartManualFeeding(c.Anna, c.AnnaPortioner.Id, 1));
        var outcomes = c.State.LogEntries.Where(e => e.FeedingOutcome.HasValue).ToList();
        Assert.Equal(2, outcomes.Count);
        Assert.Contains(outcomes, e => e.FeedingOutcome == FeedingOutcome.Partial &&
            e.RequestedGrams == 20 && e.DispensedGrams == 15);
        Assert.Contains(outcomes, e => e.FeedingOutcome == FeedingOutcome.Failed && e.DispensedGrams is null);
        var path = Path.GetTempFileName();
        try
        {
            var storage = new JsonStateStorage();
            storage.Save(c.State, path);
            var restored = storage.Load(path);
            Assert.Equal(2, restored.LogEntries.Count(e => e.FeedingOutcome.HasValue));
            Assert.Equal(15, restored.LogEntries.Sum(e => e.DispensedGrams ?? 0));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CompletedFeedingHasOneOutcomeAndStartIsNotCounted()
    {
        var c = new TestContext();
        c.System.Feeding.StartManualFeeding(c.Anna, c.AnnaAuger.Id, 5);
        c.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(3));
        var result = Assert.Single(c.State.LogEntries.Where(e => e.FeedingOutcome.HasValue));
        Assert.Equal(FeedingOutcome.Completed, result.FeedingOutcome);
        Assert.Equal(5, result.RequestedGrams);
        Assert.Equal(5, result.DispensedGrams);
    }
}
