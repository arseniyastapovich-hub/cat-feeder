using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Models;

namespace CatFeeder.Core.Services;

public sealed class ScheduleService
{
    private readonly AppState _state;
    private readonly JournalService _journal;
    private readonly FeedingService _feeding;
    private readonly IScheduleFileStore _fileStore;

    public ScheduleService(
        AppState state,
        JournalService journal,
        FeedingService feeding,
        IScheduleFileStore fileStore)
    {
        _state = state;
        _journal = journal;
        _feeding = feeding;
        _fileStore = fileStore;
    }

    public IReadOnlyList<Schedule> GetSchedules(User actor)
    {
        return _state.Schedules
            .Where(schedule => schedule.AuthorId == actor.Id)
            .OrderBy(schedule => schedule.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public Schedule GetScheduleForEditing(User actor, Guid scheduleId)
    {
        var schedule = FindSchedule(scheduleId);
        if (schedule.AuthorId != actor.Id || actor.Role != UserRole.Owner)
        {
            Deny(actor, LogActions.ScheduleUpdated, "Отказ: редактировать можно только собственное расписание владельца.");
        }

        return schedule;
    }

    public Schedule CreateSchedule(
        User actor,
        string name,
        int cycleDays,
        IEnumerable<ScheduledFeeding> feedings)
    {
        if (actor.Role != UserRole.Owner)
        {
            Deny(actor, LogActions.ScheduleCreated, "Отказ: создавать расписания может только владелец.");
        }

        var normalized = NormalizeOrDeny(actor, name, cycleDays, feedings, LogActions.ScheduleCreated);
        var schedule = new Schedule
        {
            AuthorId = actor.Id,
            Name = name.Trim(),
            CycleDays = cycleDays,
            Feedings = normalized
        };

        _state.Schedules.Add(schedule);
        _journal.Append(
            actor,
            null,
            LogActions.ScheduleCreated,
            $"Создано расписание «{schedule.Name}»: цикл {schedule.CycleDays} дн., кормлений: {schedule.Feedings.Count}.");

        return schedule;
    }

    public Schedule UpdateSchedule(
        User actor,
        Guid scheduleId,
        string name,
        int cycleDays,
        IEnumerable<ScheduledFeeding> feedings)
    {
        var schedule = FindSchedule(scheduleId);
        if (actor.Role != UserRole.Owner || schedule.AuthorId != actor.Id)
        {
            Deny(actor, LogActions.ScheduleUpdated, "Отказ: изменять можно только собственное расписание владельца.");
        }

        var normalized = NormalizeOrDeny(actor, name, cycleDays, feedings, LogActions.ScheduleUpdated, schedule.Feedings);
        // Переносим отметки по идентификаторам записей текущего цикла.
        foreach (var assignment in _state.Assignments.Where(item => item.ScheduleId == schedule.Id))
        {
            MigrateCompletionKeys(assignment, schedule);
            var oldCycle = CycleStart(assignment, schedule.CycleDays, _state.SimulationTime);
            var newCycle = CycleStart(assignment, cycleDays, _state.SimulationTime);
            var retained = new HashSet<string>(StringComparer.Ordinal);
            foreach (var oldEntry in schedule.Feedings)
            {
                var newEntry = normalized.FirstOrDefault(item => item.Id == oldEntry.Id);
                if (newEntry is not null && assignment.CompletedEventKeys.Contains(CompletionKey(oldCycle, oldEntry.Id)))
                    retained.Add(CompletionKey(newCycle, newEntry.Id));
            }
            assignment.CompletedEventKeys = retained;
        }
        schedule.Name = name.Trim();
        schedule.CycleDays = cycleDays;
        schedule.Feedings = normalized;

        _journal.Append(
            actor,
            null,
            LogActions.ScheduleUpdated,
            $"Изменено расписание «{schedule.Name}»: цикл {schedule.CycleDays} дн., кормлений: {schedule.Feedings.Count}.");

        return schedule;
    }

    public int AssignSchedule(User actor, Guid scheduleId, IReadOnlyCollection<Guid> feederIds)
    {
        if (actor.Role != UserRole.Owner)
        {
            Deny(actor, LogActions.ScheduleAssigned, "Отказ: назначать расписания может только владелец.");
        }

        var schedule = FindSchedule(scheduleId);
        if (schedule.AuthorId != actor.Id)
        {
            Deny(actor, LogActions.ScheduleAssigned, "Отказ: назначать можно только собственное расписание.");
        }

        var distinctFeederIds = feederIds.Distinct().ToList();
        if (distinctFeederIds.Count == 0)
        {
            Deny(actor, LogActions.ScheduleAssigned, "Отказ: выберите хотя бы одну кормушку.");
        }

        var feeders = new List<Feeder>();
        foreach (var feederId in distinctFeederIds)
        {
            var feeder = _state.Feeders.FirstOrDefault(candidate => candidate.Id == feederId);
            if (feeder is null)
            {
                Deny(actor, LogActions.ScheduleAssigned, "Отказ: кормушка не найдена.");
            }

            if (feeder.OwnerId != actor.Id)
            {
                Deny(actor, feeder, LogActions.ScheduleAssigned, "Отказ: нельзя назначить расписание на чужую кормушку.");
            }

            feeders.Add(feeder);
        }

        foreach (var feeder in feeders)
        {
            var oldAssignment = _state.Assignments.FirstOrDefault(assignment => assignment.FeederId == feeder.Id);
            // Повторное сохранение не начинает цикл заново.
            if (oldAssignment?.ScheduleId == schedule.Id)
            {
                continue;
            }
            string replacedText = string.Empty;
            if (oldAssignment is not null)
            {
                var oldSchedule = _state.Schedules.FirstOrDefault(candidate => candidate.Id == oldAssignment.ScheduleId);
                replacedText = oldSchedule is null
                    ? " Прежнее назначение заменено."
                    : $" Прежнее расписание «{oldSchedule.Name}» заменено.";
                _state.Assignments.Remove(oldAssignment);
            }

            _state.Assignments.Add(new ScheduleAssignment
            {
                FeederId = feeder.Id,
                ScheduleId = schedule.Id,
                StartCycleTime = _state.SimulationTime
            });

            _journal.Append(
                actor,
                feeder,
                LogActions.ScheduleAssigned,
                $"На кормушку «{feeder.Name}» назначено расписание «{schedule.Name}» " +
                $"с {_state.SimulationTime:dd.MM.yyyy HH:mm}.{replacedText}");
        }

        return feeders.Count;
    }

    public void SetScheduleAssignments(User actor, Guid scheduleId, IReadOnlyCollection<Guid> selectedIds)
    {
        var schedule = FindSchedule(scheduleId);
        if (actor.Role != UserRole.Owner || schedule.AuthorId != actor.Id)
        {
            Deny(actor, LogActions.ScheduleAssigned, "Отказ: изменять можно только назначения своего расписания.");
        }

        var selected = selectedIds.Distinct().ToHashSet();
        foreach (var id in selected)
        {
            var feeder = _state.Feeders.FirstOrDefault(item => item.Id == id);
            if (feeder is null || feeder.OwnerId != actor.Id)
            {
                Deny(actor, LogActions.ScheduleAssigned, "Отказ: кормушка не найдена или принадлежит другому владельцу.");
            }
        }

        var removed = _state.Assignments
            .Where(item => item.ScheduleId == scheduleId && !selected.Contains(item.FeederId))
            .Select(item => item.FeederId).ToList();
        foreach (var id in removed)
        {
            UnassignSchedule(actor, id);
        }
        if (selected.Count > 0)
        {
            AssignSchedule(actor, scheduleId, selected);
        }
    }

    public ScheduleAssignment? GetAssignment(Guid feederId)
    {
        return _state.Assignments.FirstOrDefault(assignment => assignment.FeederId == feederId);
    }

    public void UnassignSchedule(User actor, Guid feederId)
    {
        var feeder = _state.Feeders.FirstOrDefault(item => item.Id == feederId);
        if (actor.Role != UserRole.Owner || feeder is null || feeder.OwnerId != actor.Id)
        {
            Deny(actor, LogActions.ScheduleAssigned, "Отказ: изменить назначение может только владелец кормушки.");
        }

        var assignment = GetAssignment(feederId);
        if (assignment is null)
        {
            Deny(actor, feeder, LogActions.ScheduleAssigned, "Отказ: расписание не назначено.");
        }

        _state.Assignments.Remove(assignment);
        _journal.Append(actor, feeder, LogActions.ScheduleAssigned, "Назначение расписания отменено.");
    }

    public string? GetAssignedScheduleName(Guid feederId)
    {
        var assignment = GetAssignment(feederId);
        if (assignment is null)
        {
            return null;
        }

        return _state.Schedules.FirstOrDefault(schedule => schedule.Id == assignment.ScheduleId)?.Name;
    }

    public int? GetCycleDay(Guid feederId)
    {
        var assignment = GetAssignment(feederId);
        if (assignment is null) return null;
        var schedule = FindSchedule(assignment.ScheduleId);
        return (_state.SimulationTime.Date - assignment.StartCycleTime.Date).Days % schedule.CycleDays + 1;
    }

    public (DateTime Time, ScheduledFeeding Feeding)? GetNextFeeding(Guid feederId)
    {
        return GetUpcomingFeedings(feederId, 1)
            .Select(item => ((DateTime Time, ScheduledFeeding Feeding)?)item).FirstOrDefault();
    }

    public IReadOnlyList<(DateTime Time, ScheduledFeeding Feeding)> GetUpcomingFeedings(Guid feederId, int limit)
    {
        if (limit <= 0) return Array.Empty<(DateTime, ScheduledFeeding)>();
        var assignment = GetAssignment(feederId);
        var schedule = assignment is null ? null : _state.Schedules.FirstOrDefault(item => item.Id == assignment.ScheduleId);
        if (assignment is null || schedule is null) return Array.Empty<(DateTime, ScheduledFeeding)>();
        MigrateCompletionKeys(assignment, schedule);
        var now = _state.SimulationTime;
        var horizon = schedule.CycleDays * 2;
        var until = now > DateTime.MaxValue.AddDays(-horizon)
            ? DateTime.MaxValue : now.AddDays(horizon);
        return GetDueOccurrences(assignment, schedule, now, until)
            .Where(item => !assignment.CompletedEventKeys.Contains(CompletionKey(
                CycleStart(assignment, schedule.CycleDays, item.Occurrence), item.Feeding.Id)))
            .OrderBy(item => item.Occurrence)
            .Take(limit)
            .Select(item => (item.Occurrence, item.Feeding))
            .ToList();
    }

    public int GetAssignedFeederCount(Guid scheduleId)
    {
        return _state.Assignments.Count(assignment => assignment.ScheduleId == scheduleId);
    }

    public Schedule ImportSchedule(User actor, string path)
    {
        ScheduleFileData data;
        try
        {
            data = _fileStore.Read(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or ArgumentException)
        {
            var message = $"Не удалось импортировать расписание: {ex.Message}";
            _journal.Append(actor, null, LogActions.ScheduleImported, $"Отказ: {message}");
            throw new DomainException(message);
        }

        var normalized = NormalizeOrDeny(
            actor,
            data.Name,
            data.CycleDays,
            data.Feedings,
            LogActions.ScheduleImported);

        var schedule = new Schedule
        {
            AuthorId = actor.Id,
            Name = data.Name.Trim(),
            CycleDays = data.CycleDays,
            Feedings = normalized
        };

        _state.Schedules.Add(schedule);
        _journal.Append(
            actor,
            null,
            LogActions.ScheduleImported,
            $"Импортировано расписание «{schedule.Name}» из файла {Path.GetFileName(path)}. " +
            $"Цикл {schedule.CycleDays} дн., кормлений: {schedule.Feedings.Count}.", operationSucceeded: true);

        return schedule;
    }

    public void ExportSchedule(User actor, Guid scheduleId, string path)
    {
        var schedule = FindSchedule(scheduleId);
        if (schedule.AuthorId != actor.Id)
        {
            Deny(actor, LogActions.ScheduleExported, "Отказ: экспортировать можно только расписание из собственной коллекции.");
        }

        var data = new ScheduleFileData
        {
            Name = schedule.Name,
            CycleDays = schedule.CycleDays,
            Feedings = schedule.Feedings.Select(feeding => feeding.Clone()).ToList()
        };

        try
        {
            _fileStore.Write(path, data);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            var message = $"Не удалось экспортировать расписание: {ex.Message}";
            _journal.Append(actor, null, LogActions.ScheduleExported, $"Отказ: {message}");
            throw new DomainException(message);
        }

        _journal.Append(
            actor,
            null,
            LogActions.ScheduleExported,
            $"Экспортировано расписание «{schedule.Name}» в файл {Path.GetFileName(path)}.", operationSucceeded: true);
    }

    public void ProcessDueEvents(DateTime previousTime, DateTime currentTime)
    {
        if (currentTime <= previousTime)
        {
            return;
        }

        foreach (var assignment in _state.Assignments.ToList())
        {
            var schedule = _state.Schedules.FirstOrDefault(candidate => candidate.Id == assignment.ScheduleId);
            if (schedule is null)
            {
                continue;
            }

            foreach (var due in GetDueOccurrences(assignment, schedule, previousTime, currentTime)
                .OrderBy(item => item.Occurrence))
            {
                MigrateCompletionKeys(assignment, schedule);
                var key = CompletionKey(CycleStart(assignment, schedule.CycleDays, due.Occurrence), due.Feeding.Id);
                if (!assignment.CompletedEventKeys.Add(key))
                {
                    continue;
                }

                var feeder = _state.Feeders.FirstOrDefault(candidate => candidate.Id == assignment.FeederId);
                if (feeder is null)
                {
                    continue;
                }

                _feeding.StartScheduledFeeding(feeder, schedule, due.Feeding);
            }
        }
    }

    private static DateTime CycleStart(ScheduleAssignment assignment, int days, DateTime time)
    {
        var start = assignment.StartCycleTime.Date;
        var elapsed = Math.Max(0, (time.Date - start).Days);
        return start.AddDays(elapsed / days * days);
    }

    private static string CompletionKey(DateTime cycle, Guid entryId) =>
        FormattableString.Invariant($"v2:{cycle.Ticks}:{entryId:N}");

    private static void MigrateCompletionKeys(ScheduleAssignment assignment, Schedule schedule)
    {
        // Старые состояния хранят время события в тиках. Привязываем его к записи до редактирования.
        if (assignment.CompletedEventKeys.All(key => key.StartsWith("v2:", StringComparison.Ordinal))) return;
        var legacy = assignment.CompletedEventKeys.Where(key => !key.StartsWith("v2:", StringComparison.Ordinal)).ToList();
        foreach (var key in legacy)
        {
            if (long.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) &&
                ticks >= assignment.StartCycleTime.Ticks && ticks <= DateTime.MaxValue.Ticks)
            {
                var occurrence = new DateTime(ticks);
                var cycle = CycleStart(assignment, schedule.CycleDays, occurrence);
                var day = (occurrence.Date - cycle).Days + 1;
                var entry = schedule.Feedings.FirstOrDefault(item =>
                    item.Day == day && item.Time == TimeOnly.FromDateTime(occurrence));
                if (entry is not null)
                    assignment.CompletedEventKeys.Add(CompletionKey(cycle, entry.Id));
            }
            assignment.CompletedEventKeys.Remove(key);
        }
    }

    private static IEnumerable<(ScheduledFeeding Feeding, DateTime Occurrence)> GetDueOccurrences(
        ScheduleAssignment assignment,
        Schedule schedule,
        DateTime previousTime,
        DateTime currentTime)
    {
        if (schedule.CycleDays is not (1 or 2))
        {
            yield break;
        }

        var start = assignment.StartCycleTime;
        var cycleDays = schedule.CycleDays;

        foreach (var feeding in schedule.Feedings)
        {
            // Считаем в тиках, чтобы не выйти за пределы DateTime на последнем цикле.
            var first = start.Date.Ticks + (feeding.Day - 1) * TimeSpan.TicksPerDay + feeding.Time.Ticks;
            var period = cycleDays * TimeSpan.TicksPerDay;
            var after = Math.Max(start.Ticks, previousTime.Ticks);
            var next = first > after ? first : first + ((after - first) / period + 1) * period;
            for (var ticks = next; ticks <= currentTime.Ticks; ticks += period)
            {
                var occurrence = new DateTime(ticks, start.Kind);
                yield return (feeding, occurrence);
            }
        }
    }

    private List<ScheduledFeeding> NormalizeOrDeny(
        User actor,
        string name,
        int cycleDays,
        IEnumerable<ScheduledFeeding> feedings,
        string action,
        IReadOnlyList<ScheduledFeeding>? previous = null)
    {
        var error = Validate(name, cycleDays, feedings, previous, out var normalized);
        if (error is not null)
        {
            var message = $"Отказ: {error}";
            _journal.Append(actor, null, action, message);
            throw new DomainException(message);
        }

        return normalized;
    }

    private static string? Validate(
        string name,
        int cycleDays,
        IEnumerable<ScheduledFeeding> feedings,
        IReadOnlyList<ScheduledFeeding>? previous,
        out List<ScheduledFeeding> normalized)
    {
        normalized = new List<ScheduledFeeding>();
        var normalizedName = (name ?? string.Empty).Trim();
        if (normalizedName.Length is < 1 or > 80)
        {
            return "название расписания должно содержать от 1 до 80 символов.";
        }

        if (cycleDays is not (1 or 2))
        {
            return "длительность цикла должна быть 1 или 2 дня.";
        }

        if (feedings is null)
        {
            return "список кормлений отсутствует.";
        }

        var source = feedings.ToList();
        if (source.Count == 0)
        {
            return "расписание должно содержать хотя бы одно кормление.";
        }

        var seenTimes = new HashSet<(int Day, TimeOnly Time)>();
        var seenIds = new HashSet<Guid>();
        foreach (var feeding in source)
        {
            if (feeding is null)
            {
                return "запись кормления отсутствует.";
            }
            if (feeding.Id == Guid.Empty || !seenIds.Add(feeding.Id))
                return "идентификаторы записей кормления должны быть уникальными.";

            if (feeding.Day < 1 || feeding.Day > cycleDays)
            {
                return $"день {feeding.Day} не входит в цикл из {cycleDays} дн.";
            }

            if (feeding.Portions <= 0)
            {
                return "число порций дозатора должно быть положительным.";
            }

            var unchangedLegacyMass = previous?.Any(item =>
                item.Id == feeding.Id && item.TargetGrams == feeding.TargetGrams) == true;
            if (feeding.TargetGrams <= 0m || (!unchangedLegacyMass &&
                (feeding.TargetGrams is < 0.001m or > 100_000m || decimal.Round(feeding.TargetGrams, 3) != feeding.TargetGrams)))
            {
                return "масса для шнека должна быть от 0,001 до 100 000 г с точностью до 0,001 г.";
            }

            var minuteTime = new TimeOnly(feeding.Time.Hour, feeding.Time.Minute);
            if (!seenTimes.Add((feeding.Day, minuteTime)))
            {
                return $"время {minuteTime:HH:mm} повторяется в дне {feeding.Day}.";
            }

            normalized.Add(new ScheduledFeeding
            {
                Id = feeding.Id,
                Day = feeding.Day,
                Time = minuteTime,
                Portions = feeding.Portions,
                TargetGrams = feeding.TargetGrams
            });
        }

        normalized = normalized
            .OrderBy(feeding => feeding.Day)
            .ThenBy(feeding => feeding.Time)
            .ToList();

        return null;
    }

    private Schedule FindSchedule(Guid scheduleId)
    {
        var schedule = _state.Schedules.FirstOrDefault(candidate => candidate.Id == scheduleId);
        if (schedule is null)
        {
            throw new DomainException("Расписание не найдено.");
        }

        return schedule;
    }

    [DoesNotReturn]
    private void Deny(User actor, string action, string message)
    {
        _journal.Append(actor, null, action, message);
        throw new DomainException(message);
    }

    [DoesNotReturn]
    private void Deny(User actor, Feeder feeder, string action, string message)
    {
        _journal.Append(actor, feeder, action, message);
        throw new DomainException(message);
    }
}
