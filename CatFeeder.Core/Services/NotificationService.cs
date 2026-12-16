using CatFeeder.Core.Models;

namespace CatFeeder.Core.Services;

public enum NotificationSeverity
{
    Information,
    Warning,
    Critical
}

public sealed record AppNotification(
    string Key,
    string Title,
    string Message,
    NotificationSeverity Severity,
    DateTime Timestamp,
    Guid? FeederId);

public static class NotificationService
{
    public static IReadOnlyList<AppNotification> GetNotifications(CatFeederSystem system, User user)
    {
        user = system.State.Users.FirstOrDefault(u => u.Id == user.Id) ?? throw new UnauthorizedAccessException("Пользователь не найден.");
        var feeders = system.State.Feeders
            .Where(f => user.Role == UserRole.Administrator || f.OwnerId == user.Id)
            .ToList();
        var result = new List<AppNotification>();
        foreach (var feeder in feeders)
        {
            var time = system.State.SimulationTime;
            if (feeder.IsHopperEmpty())
                result.Add(new($"hopper-empty:{feeder.Id}", "Бак пуст", $"{feeder.Name}: требуется пополнение.", NotificationSeverity.Critical, time, feeder.Id));
            else if (feeder.CapacityGrams > 0 && feeder.HopperGrams <= feeder.CapacityGrams * 0.2m)
                result.Add(new($"hopper-low:{feeder.Id}", "Мало корма", $"{feeder.Name}: в баке {feeder.HopperGrams:0.###} г.", NotificationSeverity.Warning, time, feeder.Id));
            if (feeder.BowlEmptyAnnounced && feeder.BowlGrams <= 0.0001m)
                result.Add(new($"bowl-empty:{feeder.Id}", "Миска пуста", $"{feeder.Name}: корм в миске закончился.", NotificationSeverity.Warning, time, feeder.Id));
        }

        // Feeding outcomes are explicit. Older entries may have an amount without an outcome.
        var history = system.Journal.GetVisibleEntries(user).Reverse()
            .Where(e => (e.Action == LogActions.ManualFeeding || e.Action == LogActions.AutomaticFeeding) &&
                        (e.FeedingOutcome.HasValue || e.DispensedGrams.HasValue))
            .OrderByDescending(e => e.Time).Take(100);
        foreach (var entry in history)
        {
            var (title, severity) = entry.FeedingOutcome switch
            {
                FeedingOutcome.Partial => ("Частичная выдача", NotificationSeverity.Warning),
                FeedingOutcome.Failed => ("Выдача не выполнена", NotificationSeverity.Warning),
                FeedingOutcome.Completed => ("Выдача завершена", NotificationSeverity.Information),
                _ => ("Запись о выдаче", NotificationSeverity.Information)
            };
            var name = entry.FeederName ?? "Кормушка";
            var amount = entry.DispensedGrams is { } actual
                ? entry.RequestedGrams is { } requested
                    ? $"Выдано {actual:0.###} г из {requested:0.###} г."
                    : $"Выдано {actual:0.###} г."
                : entry.Result;
            result.Add(new($"journal:{entry.Id}", title, $"{name}: {amount}",
                severity, entry.Time, entry.FeederId));
        }
        foreach (var entry in system.Journal.GetVisibleEntries(user).Where(e => e.Action == LogActions.SaveState && e.OperationSucceeded == false))
            result.Add(new($"save:{entry.Id}", "Ошибка сохранения", entry.Result, NotificationSeverity.Critical, entry.Time, null));
        foreach (var entry in system.Journal.GetVisibleEntries(user).Where(e => e.OperationSucceeded == true &&
                     (e.Action == LogActions.Replenish || e.Action == LogActions.ScheduleImported ||
                      e.Action == LogActions.ScheduleExported || e.Action == LogActions.ExportJournal))
                     .OrderByDescending(e => e.Time).Take(30))
        {
            string? title = entry.Action switch
            {
                LogActions.Replenish => "Бак пополнен",
                LogActions.ScheduleImported => "Расписание импортировано",
                LogActions.ScheduleExported => "Расписание экспортировано",
                LogActions.ExportJournal => "Журнал экспортирован",
                _ => null
            };
            if (title is not null)
                result.Add(new($"operation:{entry.Id}", title, entry.Result, NotificationSeverity.Information, entry.Time, entry.FeederId));
        }
        return result.DistinctBy(n => n.Key)
            .OrderByDescending(n => n.Severity).ThenByDescending(n => n.Timestamp).ToList();
    }

}
