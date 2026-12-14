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

        var normalized = NormalizeOrDeny(actor, name, cycleDays, feedings, LogActions.ScheduleUpdated);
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

    public (DateTime Time, ScheduledFeeding Feeding)? GetNextFeeding(Guid feederId)
    {
        var assignment = GetAssignment(feederId);
        var schedule = assignment is null ? null : _state.Schedules.FirstOrDefault(item => item.Id == assignment.ScheduleId);
        if (assignment is null || schedule is null) return null;
        var now = _state.SimulationTime;
        return GetDueOccurrences(assignment, schedule, now, now.AddDays(schedule.CycleDays + 1))
            .OrderBy(item => item.Occurrence)
            .Select(item => ((DateTime Time, ScheduledFeeding Feeding)?)(item.Occurrence, item.Feeding))
            .FirstOrDefault();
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
            $"Цикл {schedule.CycleDays} дн., кормлений: {schedule.Feedings.Count}.");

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
            $"Экспортировано расписание «{schedule.Name}» в файл {Path.GetFileName(path)}.");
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

            foreach (var due in GetDueOccurrences(assignment, schedule, previousTime, currentTime))
            {
                var key = due.Occurrence.Ticks.ToString(CultureInfo.InvariantCulture);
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
            var first = start.Date
                .AddDays(feeding.Day - 1)
                .Add(feeding.Time.ToTimeSpan());

            var minCycle = (long)Math.Floor(
                (previousTime - first).TotalDays / cycleDays) - 1;
            var maxCycle = (long)Math.Ceiling(
                (currentTime - first).TotalDays / cycleDays) + 1;

            if (minCycle < 0)
            {
                minCycle = 0;
            }

            for (var cycle = minCycle; cycle <= maxCycle; cycle++)
            {
                var occurrence = first.AddDays(cycle * cycleDays);
                if (occurrence <= start || occurrence <= previousTime || occurrence > currentTime)
                {
                    continue;
                }

                yield return (feeding, occurrence);
            }
        }
    }

    private List<ScheduledFeeding> NormalizeOrDeny(
        User actor,
        string name,
        int cycleDays,
        IEnumerable<ScheduledFeeding> feedings,
        string action)
    {
        var error = Validate(name, cycleDays, feedings, out var normalized);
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
        foreach (var feeding in source)
        {
            if (feeding is null)
            {
                return "запись кормления отсутствует.";
            }

            if (feeding.Day < 1 || feeding.Day > cycleDays)
            {
                return $"день {feeding.Day} не входит в цикл из {cycleDays} дн.";
            }

            if (feeding.Portions <= 0)
            {
                return "число порций дозатора должно быть положительным.";
            }

            if (feeding.TargetGrams <= 0m)
            {
                return "целевая масса для шнека должна быть положительной.";
            }

            var minuteTime = new TimeOnly(feeding.Time.Hour, feeding.Time.Minute);
            if (!seenTimes.Add((feeding.Day, minuteTime)))
            {
                return $"время {minuteTime:HH:mm} повторяется в дне {feeding.Day}.";
            }

            normalized.Add(new ScheduledFeeding
            {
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
