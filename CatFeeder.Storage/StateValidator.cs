using System.Diagnostics.CodeAnalysis;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.Storage;

internal static class StateValidator
{
    public static void Validate(AppState state)
    {
        if (state.SchemaVersion != AppState.CurrentSchemaVersion)
        {
            Fail($"неподдерживаемая версия схемы {state.SchemaVersion}.");
        }

        if (state.Users is null || state.Feeders is null || state.Schedules is null ||
            state.Assignments is null || state.LogEntries is null)
        {
            Fail("один из обязательных списков отсутствует.");
        }

        if (state.Users.Count == 0 || state.Users.All(user => user.Role != UserRole.Administrator))
        {
            Fail("в состоянии нет администратора.");
        }

        if (!SimulationSpeeds.IsAllowed(state.SimulationSpeedMultiplier))
        {
            Fail("недопустимая скорость симуляции.");
        }

        var userIds = new HashSet<Guid>();
        var logins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var user in state.Users)
        {
            if (user is null)
            {
                Fail("в списке пользователей есть пустая запись.");
            }

            if (!userIds.Add(user.Id))
            {
                Fail("повторяющийся идентификатор пользователя.");
            }

            if (string.IsNullOrWhiteSpace(user.Login) || !logins.Add(user.Login))
            {
                Fail("пустой или повторяющийся логин пользователя.");
            }

            if (string.IsNullOrWhiteSpace(user.DisplayName))
            {
                Fail("пустое имя пользователя.");
            }

            if (!Enum.IsDefined(user.Role))
            {
                Fail("неизвестная роль пользователя.");
            }

            if (string.IsNullOrWhiteSpace(user.PasswordHash) || string.IsNullOrWhiteSpace(user.PasswordSalt))
            {
                Fail("у пользователя отсутствует хеш или соль пароля.");
            }
        }

        var feederIds = new HashSet<Guid>();
        foreach (var feeder in state.Feeders)
        {
            if (feeder is null)
            {
                Fail("в списке кормушек есть пустая запись.");
            }

            if (!feederIds.Add(feeder.Id))
            {
                Fail("повторяющийся идентификатор кормушки.");
            }

            var owner = state.Users.FirstOrDefault(user => user.Id == feeder.OwnerId);
            if (owner is null || owner.Role != UserRole.Owner)
            {
                Fail($"у кормушки «{feeder.Name}» не найден владелец.");
            }

            if (string.IsNullOrWhiteSpace(feeder.Name))
            {
                Fail("пустое название кормушки.");
            }

            if (!Enum.IsDefined(feeder.Type))
            {
                Fail($"неизвестный тип кормушки «{feeder.Name}».");
            }

            if (feeder.CapacityGrams <= 0m || feeder.HopperGrams < 0m || feeder.BowlGrams < 0m)
            {
                Fail($"отрицательные или нулевые массы у кормушки «{feeder.Name}».");
            }

            if (feeder.HopperGrams > feeder.CapacityGrams + 0.0001m)
            {
                Fail($"запас кормушки «{feeder.Name}» превышает ёмкость.");
            }

            if (feeder.PortionGrams <= 0m || feeder.AugerRateGramsPerSecond <= 0m)
            {
                Fail($"некорректные параметры механизма кормушки «{feeder.Name}».");
            }

            if (feeder.Labels is null || feeder.Labels.Any(string.IsNullOrWhiteSpace))
            {
                Fail($"некорректные метки кормушки «{feeder.Name}».");
            }

            if (feeder.ActiveFeeding is { } active)
            {
                if (active.RequestedGrams <= 0m ||
                    active.DispensedGrams < 0m ||
                    active.DispensedGrams > active.RequestedGrams + 0.0001m)
                {
                    Fail($"некорректное состояние незавершённой выдачи кормушки «{feeder.Name}».");
                }

                if (!Enum.IsDefined(active.Source))
                {
                    Fail($"неизвестный источник выдачи кормушки «{feeder.Name}».");
                }
            }
        }

        var scheduleIds = new HashSet<Guid>();
        foreach (var schedule in state.Schedules)
        {
            if (schedule is null)
            {
                Fail("в списке расписаний есть пустая запись.");
            }

            if (!scheduleIds.Add(schedule.Id))
            {
                Fail("повторяющийся идентификатор расписания.");
            }

            if (!state.Users.Any(user => user.Id == schedule.AuthorId))
            {
                Fail($"у расписания «{schedule.Name}» не найден автор.");
            }

            if (string.IsNullOrWhiteSpace(schedule.Name))
            {
                Fail("пустое название расписания.");
            }

            if (schedule.CycleDays is not (1 or 2))
            {
                Fail($"некорректная длительность цикла расписания «{schedule.Name}».");
            }

            if (schedule.Feedings is null || schedule.Feedings.Count == 0)
            {
                Fail($"расписание «{schedule.Name}» не содержит кормлений.");
            }

            var times = new HashSet<(int Day, TimeOnly Time)>();
            foreach (var feeding in schedule.Feedings)
            {
                if (feeding is null ||
                    feeding.Day < 1 ||
                    feeding.Day > schedule.CycleDays ||
                    feeding.Portions <= 0 ||
                    feeding.TargetGrams <= 0m)
                {
                    Fail($"некорректная запись расписания «{schedule.Name}».");
                }

                if (!times.Add((feeding.Day, feeding.Time)))
                {
                    Fail($"повторяющееся время в расписании «{schedule.Name}».");
                }
            }
        }

        var assignedFeeders = new HashSet<Guid>();
        foreach (var assignment in state.Assignments)
        {
            if (assignment is null)
            {
                Fail("в списке назначений есть пустая запись.");
            }

            if (!assignedFeeders.Add(assignment.FeederId))
            {
                Fail("у одной кормушки больше одного активного назначения.");
            }

            var feeder = state.Feeders.FirstOrDefault(candidate => candidate.Id == assignment.FeederId);
            if (feeder is null)
            {
                Fail("назначение ссылается на несуществующую кормушку.");
            }

            var schedule = state.Schedules.FirstOrDefault(candidate => candidate.Id == assignment.ScheduleId);
            if (schedule is null)
            {
                Fail("назначение ссылается на несуществующее расписание.");
            }

            if (schedule.AuthorId != feeder.OwnerId)
            {
                Fail("назначение связывает кормушку с чужим расписанием.");
            }

            if (assignment.CompletedEventKeys is null)
            {
                Fail("в назначении отсутствует список выполненных событий.");
            }
        }

        foreach (var entry in state.LogEntries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Action))
            {
                Fail("в журнале есть некорректная запись.");
            }
        }
    }

    [DoesNotReturn]
    private static void Fail(string message)
    {
        throw new StateStorageException($"Файл состояния повреждён: {message}");
    }
}
