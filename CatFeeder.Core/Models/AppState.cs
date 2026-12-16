namespace CatFeeder.Core.Models;

public sealed class AppState
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public DateTime SimulationTime { get; set; } = new(2026, 1, 1, 7, 30, 0);

    public bool SimulationPaused { get; set; }

    public bool IsDemonstration { get; set; }

    public Dictionary<Guid, bool> ToastPreferences { get; set; } = new();

    public Dictionary<Guid, InterfacePreferences> InterfacePreferences { get; set; } = new();

    public int SimulationSpeedMultiplier { get; set; } = 60;

    public List<User> Users { get; set; } = new();

    public List<Feeder> Feeders { get; set; } = new();

    public List<Schedule> Schedules { get; set; } = new();

    public List<ScheduleAssignment> Assignments { get; set; } = new();

    public List<LogEntry> LogEntries { get; set; } = new();
}
