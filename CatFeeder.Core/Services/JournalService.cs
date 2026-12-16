using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Models;

namespace CatFeeder.Core.Services;

public sealed class JournalService
{
    private readonly AppState _state;

    public JournalService(AppState state)
    {
        _state = state;
    }

    public LogEntry Append(
        User? user,
        Feeder? feeder,
        string action,
        string result,
        decimal? dispensedGrams = null,
        decimal? requestedGrams = null,
        FeedingOutcome? feedingOutcome = null,
        bool? operationSucceeded = null)
    {
        var entry = new LogEntry
        {
            Time = _state.SimulationTime,
            UserId = user?.Id,
            FeederId = feeder?.Id,
            UserName = user?.DisplayName,
            FeederName = feeder?.Name,
            Action = action,
            Result = result,
            DispensedGrams = dispensedGrams,
            RequestedGrams = requestedGrams,
            FeedingOutcome = feedingOutcome,
            OperationSucceeded = operationSucceeded
        };

        _state.LogEntries.Add(entry);
        return entry;
    }

    public IReadOnlyList<LogEntry> GetAllEntries()
    {
        return _state.LogEntries.ToList();
    }

    public IReadOnlyList<LogEntry> GetVisibleEntries(User actor)
    {
        if (actor.Role == UserRole.Administrator)
        {
            return _state.LogEntries.ToList();
        }

        var ownedFeederIds = _state.Feeders
            .Where(feeder => feeder.OwnerId == actor.Id)
            .Select(feeder => feeder.Id)
            .ToHashSet();

        return _state.LogEntries
            .Where(entry =>
                (entry.FeederId is { } feederId && ownedFeederIds.Contains(feederId)) ||
                (entry.FeederId is null && entry.UserId == actor.Id))
            .ToList();
    }

    public decimal GetTotalDispensedGrams()
    {
        return _state.LogEntries.Sum(entry => entry.DispensedGrams ?? 0m);
    }

    public int ExportCsv(User actor, string path, ILogCsvExporter exporter)
    {
        var visible = GetVisibleEntries(actor);
        var rows = visible
            .Select(entry => new LogExportRow(
                entry.Time,
                entry.UserName ?? string.Empty,
                entry.FeederName ?? string.Empty,
                entry.Action,
                entry.Result,
                entry.DispensedGrams))
            .ToList();

        try
        {
            exporter.Export(path, rows);
            Append(
                actor,
                null,
                LogActions.ExportJournal,
                $"Журнал экспортирован: {Path.GetFileName(path)}. Записей: {rows.Count}.", operationSucceeded: true);
            return rows.Count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Append(
                actor,
                null,
                LogActions.ExportJournal,
                $"Ошибка экспорта журнала: {ex.Message}");
            throw new DomainException($"Не удалось экспортировать журнал: {ex.Message}");
        }
    }
}
