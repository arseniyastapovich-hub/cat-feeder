using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.Tests;

public sealed class NotificationTests
{
    [Fact]
    public void NotificationsRespectStoredRolesAndKeepStableKeys()
    {
        var c = new TestContext();
        c.AnnaPortioner.HopperGrams = 0;
        c.BorisPortioner.HopperGrams = 1;
        var forged = new User { Id = c.Anna.Id, Role = UserRole.Administrator };
        var first = NotificationService.GetNotifications(c.System, forged);
        Assert.Contains(first, n => n.FeederId == c.AnnaPortioner.Id && n.Severity == NotificationSeverity.Critical);
        Assert.DoesNotContain(first, n => n.FeederId == c.BorisPortioner.Id);
        Assert.Equal(first.Select(n => n.Key), NotificationService.GetNotifications(c.System, c.Anna).Select(n => n.Key));
        Assert.Contains(NotificationService.GetNotifications(c.System, c.Admin), n => n.FeederId == c.BorisPortioner.Id);
        Assert.Throws<UnauthorizedAccessException>(() => NotificationService.GetNotifications(c.System, new User()));
    }

    [Fact]
    public void OutcomesAndSaveErrorsAreVisibleOnlyToTheirOwner()
    {
        var c = new TestContext();
        c.AnnaPortioner.HopperGrams = 15;
        c.System.Feeding.StartManualFeeding(c.Anna, c.AnnaPortioner.Id, 2);
        c.System.Journal.Append(c.Anna, null, LogActions.SaveState, "Нет доступа", operationSucceeded: false);
        var notices = NotificationService.GetNotifications(c.System, c.Anna);
        Assert.Single(notices.Where(n => n.Title == "Частичная выдача"));
        Assert.Single(notices.Where(n => n.Title == "Ошибка сохранения" && n.Severity == NotificationSeverity.Critical));
        Assert.DoesNotContain(NotificationService.GetNotifications(c.System, c.Boris), n => n.Title == "Ошибка сохранения");
    }
}
