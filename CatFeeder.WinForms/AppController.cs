using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Demo;
using CatFeeder.Core.Services;
using CatFeeder.Storage;

namespace CatFeeder.WinForms;

public sealed class AppController
{
    private readonly JsonStateStorage _stateStorage = new();
    private bool _saveErrorAlreadyShown;

    private AppController(CatFeederSystem system, string statePath, ILogCsvExporter logCsvExporter)
    {
        System = system;
        StatePath = statePath;
        LogCsvExporter = logCsvExporter;
    }

    public CatFeederSystem System { get; }

    public string StatePath { get; }

    public ILogCsvExporter LogCsvExporter { get; }

    public static AppController Open()
    {
        var statePath = ResolveStatePath();
        var stateStorage = new JsonStateStorage();
        var scheduleStore = new JsonScheduleFileStore();

        CatFeederSystem system;
        if (File.Exists(statePath))
        {
            var state = stateStorage.Load(statePath);
            system = new CatFeederSystem(state, scheduleStore);
        }
        else
        {
            system = DemoDataFactory.Create(scheduleStore);
            stateStorage.Save(system.State, statePath);
        }

        return new AppController(system, statePath, new CsvLogExporter());
    }

    public bool TrySave(out string? error)
    {
        try
        {
            _stateStorage.Save(System.State, StatePath);
            _saveErrorAlreadyShown = false;
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is StateStorageException or IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return false;
        }
    }

    public void SaveOrShow(IWin32Window? owner, bool quiet = false)
    {
        if (TrySave(out var error))
        {
            return;
        }

        if (quiet && _saveErrorAlreadyShown)
        {
            return;
        }

        _saveErrorAlreadyShown = true;
        MessageBox.Show(
            owner,
            error ?? "Не удалось сохранить состояние.",
            "Ошибка сохранения",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    public static string ResolveStatePath()
    {
        var overridePath = Environment.GetEnvironmentVariable("CATFEEDER_STATE_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return Path.GetFullPath(overridePath);
        }

        return Path.Combine(AppContext.BaseDirectory, "data", "state.json");
    }
}
