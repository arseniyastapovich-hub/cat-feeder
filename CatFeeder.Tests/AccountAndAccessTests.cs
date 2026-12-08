using CatFeeder.Core.Models;
using CatFeeder.Core.Security;
using CatFeeder.Core.Services;

namespace CatFeeder.Tests;

public sealed class AccountAndAccessTests
{
    [Fact]
    public void AdministratorRegistersOwnersAndFeeders()
    {
        var context = new TestContext();

        Assert.Equal(3, context.State.Users.Count);
        Assert.Equal(3, context.State.Feeders.Count);
        Assert.Equal(UserRole.Administrator, context.Admin.Role);
        Assert.Equal(UserRole.Owner, context.Anna.Role);
        Assert.Equal(UserRole.Owner, context.Boris.Role);
    }

    [Fact]
    public void AddingFeederForUnknownOwnerIsRejectedAndLogged()
    {
        var context = new TestContext();
        var before = context.State.Feeders.Count;
        var logsBefore = context.State.LogEntries.Count;

        var exception = Assert.Throws<DomainException>(() =>
            context.System.Feeders.AddFeeder(
                context.Admin,
                Guid.NewGuid(),
                "Лишняя",
                FeederType.Portioner,
                1000m,
                100m,
                10m,
                2m));

        Assert.Contains("владелец не найден", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, context.State.Feeders.Count);
        Assert.Equal(logsBefore + 1, context.State.LogEntries.Count);
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.AddFeeder && entry.Result.Contains("не найден"));
    }

    [Fact]
    public void OwnerSeesOnlyOwnFeeders()
    {
        var context = new TestContext();

        var annaFeeders = context.System.Feeders.GetVisibleFeeders(context.Anna);
        var borisFeeders = context.System.Feeders.GetVisibleFeeders(context.Boris);
        var adminFeeders = context.System.Feeders.GetVisibleFeeders(context.Admin);

        Assert.Equal(2, annaFeeders.Count);
        Assert.All(annaFeeders, feeder => Assert.Equal(context.Anna.Id, feeder.OwnerId));
        Assert.Single(borisFeeders);
        Assert.Equal(context.BorisPortioner.Id, borisFeeders[0].Id);
        Assert.Equal(3, adminFeeders.Count);
    }

    [Fact]
    public void OwnerCannotControlForeignFeeder()
    {
        var context = new TestContext();
        var before = context.State.LogEntries.Count;

        var exception = Assert.Throws<DomainException>(() =>
            context.System.Feeding.StartManualFeeding(context.Anna, context.BorisPortioner.Id, 1m));

        Assert.Contains("другому владельцу", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0m, context.BorisPortioner.BowlGrams);
        Assert.Equal(100m, context.BorisPortioner.HopperGrams);
        Assert.Equal(0m, context.System.TotalDispensedGrams);
        Assert.Equal(before + 1, context.State.LogEntries.Count);
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ManualFeeding && entry.Result.Contains("другому владельцу"));
    }

    [Fact]
    public void AdministratorCannotFeedReplenishOrAssignSchedules()
    {
        var context = new TestContext();
        var schedule = context.CreateSchedule(
            context.Anna,
            "Расписание Анны",
            1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 10m });

        Assert.Throws<DomainException>(() =>
            context.System.Feeding.StartManualFeeding(context.Admin, context.AnnaPortioner.Id, 1m));
        Assert.Throws<DomainException>(() =>
            context.System.Feeders.ReplenishHopper(context.Admin, context.AnnaPortioner.Id, 50m));
        Assert.Throws<DomainException>(() =>
            context.System.Schedules.AssignSchedule(context.Admin, schedule.Id, new[] { context.AnnaPortioner.Id }));

        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ManualFeeding && entry.Result.Contains("администратор"));
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.Replenish && entry.Result.Contains("владелец"));
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ScheduleAssigned && entry.Result.Contains("владелец"));
    }

    [Fact]
    public void ForeignScheduleCannotBeEditedAssignedOrExported()
    {
        var context = new TestContext();
        var schedule = context.CreateSchedule(
            context.Anna,
            "Чужое расписание",
            1,
            new ScheduledFeeding { Day = 1, Time = new TimeOnly(9, 0), Portions = 1, TargetGrams = 10m });

        Assert.Throws<DomainException>(() =>
            context.System.Schedules.UpdateSchedule(
                context.Boris,
                schedule.Id,
                "Подмена",
                1,
                schedule.Feedings));
        Assert.Throws<DomainException>(() =>
            context.System.Schedules.AssignSchedule(
                context.Boris,
                schedule.Id,
                new[] { context.BorisPortioner.Id }));
        Assert.Throws<DomainException>(() =>
            context.System.Schedules.AssignSchedule(
                context.Anna,
                schedule.Id,
                new[] { context.BorisPortioner.Id }));

        Assert.Empty(context.State.Assignments);
        Assert.Equal("Чужое расписание", schedule.Name);
    }

    [Fact]
    public void PasswordsAreStoredAsSaltedHashes()
    {
        var context = new TestContext();

        Assert.NotEqual("anna123", context.Anna.PasswordHash);
        Assert.False(string.IsNullOrWhiteSpace(context.Anna.PasswordSalt));
        Assert.True(PasswordHasher.Verify("anna123", context.Anna.PasswordHash, context.Anna.PasswordSalt));
        Assert.False(PasswordHasher.Verify("wrong", context.Anna.PasswordHash, context.Anna.PasswordSalt));
    }

    [Fact]
    public void LoginAndLogoutAreLogged()
    {
        var context = new TestContext();
        var success = context.System.Accounts.Login("ANNA", "anna123");
        var failure = context.System.Accounts.Login("anna", "wrong");

        Assert.True(success.Success);
        Assert.NotNull(success.User);
        Assert.False(failure.Success);

        context.System.Accounts.Logout(context.Anna);

        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.Login && entry.UserId == context.Anna.Id && entry.Result.Contains("Успешный"));
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.Login && entry.UserId is null && entry.Result.Contains("Отказ"));
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.Logout && entry.UserId == context.Anna.Id);
    }

    [Fact]
    public void DuplicateLoginRegistrationIsRejected()
    {
        var context = new TestContext();
        var exception = Assert.Throws<DomainException>(() =>
            context.System.Accounts.RegisterOwner(context.Admin, "ANNA", "Дубликат", "pass123"));

        Assert.Contains("уже занят", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, context.State.Users.Count);
    }

    [Fact]
    public void AdministratorCannotChangeOwnerLabels()
    {
        var context = new TestContext();
        Assert.Throws<DomainException>(() =>
            context.System.Feeders.SetLabels(context.Admin, context.AnnaPortioner.Id, new[] { "метка" }));

        Assert.Empty(context.AnnaPortioner.Labels);
        Assert.Contains(context.State.LogEntries, entry =>
            entry.Action == LogActions.ChangeLabels && entry.Result.Contains("владелец"));
    }
}
