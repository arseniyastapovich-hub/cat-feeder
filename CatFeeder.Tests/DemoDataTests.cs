using CatFeeder.Core.Demo;
using CatFeeder.Core.Models;
using CatFeeder.Storage;

namespace CatFeeder.Tests;

public sealed class DemoDataTests
{
    [Fact]
    public void FreshDemoHasUsableAccountsHistoryAndSeparateState()
    {
        var first = DemoDataFactory.Create(new JsonScheduleFileStore());
        var second = DemoDataFactory.Create(new JsonScheduleFileStore());
        Assert.True(first.State.IsDemonstration);
        Assert.NotEqual(first.State.Users[0].Id, second.State.Users[0].Id);
        Assert.True(first.Accounts.Login("admin", "admin123").Success);
        var login = first.Accounts.Login("anna", "anna123");
        Assert.True(login.Success);
        Assert.Equal(UserRole.Owner, login.User!.Role);
        Assert.All(first.Feeders.GetVisibleFeeders(login.User), f => Assert.Equal(login.User.Id, f.OwnerId));
        Assert.Contains(first.State.Feeders, f => f.Type == FeederType.Portioner);
        Assert.Contains(first.State.Feeders, f => f.Type == FeederType.Auger);
        var history = first.State.LogEntries.Where(e => e.FeedingOutcome == FeedingOutcome.Completed).ToList();
        Assert.True(history.Select(e => e.Time.Date).Distinct().Count() >= 3);
        Assert.Contains(first.State.Feeders, f => f.CapacityGrams > 0 && f.HopperGrams < f.CapacityGrams * .2m);
    }
}
