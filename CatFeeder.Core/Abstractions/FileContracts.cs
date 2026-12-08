using CatFeeder.Core.Models;

namespace CatFeeder.Core.Abstractions;

public sealed class ScheduleFileData
{
    public string Name { get; set; } = string.Empty;

    public int CycleDays { get; set; }

    public List<ScheduledFeeding> Feedings { get; set; } = new();
}

public interface IScheduleFileStore
{
    ScheduleFileData Read(string path);

    void Write(string path, ScheduleFileData data);
}

public sealed record LogExportRow(
    DateTime Time,
    string User,
    string Feeder,
    string Action,
    string Result,
    decimal? DispensedGrams);

public interface ILogCsvExporter
{
    void Export(string path, IReadOnlyList<LogExportRow> rows);
}
