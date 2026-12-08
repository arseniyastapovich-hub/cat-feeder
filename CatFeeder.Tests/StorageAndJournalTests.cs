using System.Text;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.Storage;

namespace CatFeeder.Tests;

public sealed class StorageAndJournalTests
{
    [Fact]
    public void StateRoundTripPreservesTimeHistoryAndUnfinishedFeeding()
    {
        var directory = CreateTempDirectory();
        var path = Path.Combine(directory, "state.json");
        try
        {
            var context = new TestContext();
            context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaAuger.Id, 20m);
            context.System.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(3));

            var expectedTime = context.State.SimulationTime;
            var expectedLogCount = context.State.LogEntries.Count;
            Assert.NotNull(context.AnnaAuger.ActiveFeeding);
            Assert.Equal(6m, context.AnnaAuger.ActiveFeeding!.DispensedGrams);

            var storage = new JsonStateStorage();
            storage.Save(context.State, path);

            var loaded = storage.Load(path);
            var loadedSystem = new CatFeederSystem(loaded, new JsonScheduleFileStore());

            Assert.Equal(expectedTime, loaded.SimulationTime);
            Assert.Equal(expectedLogCount, loaded.LogEntries.Count);
            var loadedFeeder = loaded.Feeders.First(feeder => feeder.Id == context.AnnaAuger.Id);
            var active = loadedFeeder.ActiveFeeding;
            Assert.NotNull(active);
            Assert.Equal(6m, active!.DispensedGrams);
            Assert.Equal(0m, loadedSystem.TotalDispensedGrams);

            loadedSystem.Simulation.AdvanceSimulation(TimeSpan.FromSeconds(10));

            Assert.Null(loadedFeeder.ActiveFeeding);
            Assert.Equal(20m, loadedSystem.TotalDispensedGrams);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CorruptedStateIsNotOverwritten()
    {
        var directory = CreateTempDirectory();
        var path = Path.Combine(directory, "state.json");
        try
        {
            var storage = new JsonStateStorage();
            File.WriteAllText(path, "{ это не JSON", Encoding.UTF8);
            var brokenJson = File.ReadAllText(path);

            Assert.Throws<StateStorageException>(() => storage.Load(path));
            Assert.Equal(brokenJson, File.ReadAllText(path));

            File.WriteAllText(path, "{}", Encoding.UTF8);
            var emptyJson = File.ReadAllText(path);

            Assert.Throws<StateStorageException>(() => storage.Load(path));
            Assert.Equal(emptyJson, File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CompletedScheduleEventsSurviveRestart()
    {
        var directory = CreateTempDirectory();
        var path = Path.Combine(directory, "state.json");
        try
        {
            var context = new TestContext();
            var schedule = context.CreateSchedule(
                context.Anna,
                "Перезапуск",
                1,
                new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 10m });
            context.System.Schedules.AssignSchedule(context.Anna, schedule.Id, new[] { context.AnnaPortioner.Id });
            context.System.Simulation.AdvanceSimulation(TimeSpan.FromHours(1));

            var storage = new JsonStateStorage();
            storage.Save(context.State, path);
            var loaded = storage.Load(path);
            var loadedSystem = new CatFeederSystem(loaded, new JsonScheduleFileStore());

            Assert.Equal(10m, loadedSystem.TotalDispensedGrams);
            Assert.Single(loaded.Assignments.Single().CompletedEventKeys);

            loadedSystem.Simulation.AdvanceSimulation(TimeSpan.FromHours(1));
            Assert.Equal(10m, loadedSystem.TotalDispensedGrams);
            Assert.Single(
                loaded.LogEntries.Where(entry => entry.DispensedGrams.HasValue));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ScheduleExportImportCreatesOwnCopyWithoutAssignments()
    {
        var directory = CreateTempDirectory();
        var path = Path.Combine(directory, "schedule.json");
        try
        {
            var context = new TestContext();
            var schedule = context.CreateSchedule(
                context.Anna,
                "Экспорт",
                1,
                new ScheduledFeeding { Day = 1, Time = new TimeOnly(8, 0), Portions = 2, TargetGrams = 22m });
            context.System.Schedules.AssignSchedule(context.Anna, schedule.Id, new[] { context.AnnaPortioner.Id });
            var assignmentsBefore = context.State.Assignments.Count;

            context.System.Schedules.ExportSchedule(context.Anna, schedule.Id, path);
            var json = File.ReadAllText(path);
            Assert.Contains("\"name\": \"Экспорт\"", json);
            Assert.DoesNotContain("authorId", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("assignments", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("feederId", json, StringComparison.OrdinalIgnoreCase);

            var imported = context.System.Schedules.ImportSchedule(context.Boris, path);

            Assert.NotEqual(schedule.Id, imported.Id);
            Assert.Equal(context.Boris.Id, imported.AuthorId);
            Assert.Equal("Экспорт", imported.Name);
            Assert.Equal(1, imported.CycleDays);
            Assert.Equal(2, imported.Feedings.Single().Portions);
            Assert.Equal(assignmentsBefore, context.State.Assignments.Count);
            Assert.DoesNotContain(context.State.Assignments, assignment => assignment.ScheduleId == imported.Id);
            Assert.Throws<DomainException>(() =>
                context.System.Schedules.AssignSchedule(
                    context.Anna,
                    imported.Id,
                    new[] { context.AnnaPortioner.Id }));
            Assert.Throws<DomainException>(() =>
                context.System.Schedules.ExportSchedule(context.Boris, schedule.Id, Path.Combine(directory, "foreign.json")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImportRejectsInvalidStructureTimeDaysDuplicatesAndNonPositiveValues()
    {
        var directory = CreateTempDirectory();
        try
        {
            var context = new TestContext();
            var cases = new[]
            {
                """
                {"formatVersion":1,"name":"Плохое время","cycleDays":1,"feedings":[{"day":1,"time":"25:99","portions":1,"targetGrams":10}]}
                """,
                """
                {"formatVersion":1,"name":"Плохой день","cycleDays":1,"feedings":[{"day":2,"time":"08:00","portions":1,"targetGrams":10}]}
                """,
                """
                {"formatVersion":1,"name":"Ноль порций","cycleDays":1,"feedings":[{"day":1,"time":"08:00","portions":0,"targetGrams":10}]}
                """,
                """
                {"formatVersion":1,"name":"Ноль массы","cycleDays":1,"feedings":[{"day":1,"time":"08:00","portions":1,"targetGrams":0}]}
                """,
                """
                {"formatVersion":1,"name":"Дубликат","cycleDays":1,"feedings":[{"day":1,"time":"08:00","portions":1,"targetGrams":10},{"day":1,"time":"08:00","portions":2,"targetGrams":20}]}
                """,
                """
                {"formatVersion":1,"name":"Пусто","cycleDays":1,"feedings":[]}
                """
            };

            for (var i = 0; i < cases.Length; i++)
            {
                var path = Path.Combine(directory, $"bad-{i}.json");
                File.WriteAllText(path, cases[i], new UTF8Encoding(false));
                var loadedBefore = context.State.Schedules.Count;
                Assert.Throws<DomainException>(() => context.System.Schedules.ImportSchedule(context.Anna, path));
                Assert.Equal(loadedBefore, context.State.Schedules.Count);
            }

            Assert.Contains(context.State.LogEntries, entry =>
                entry.Action == LogActions.ScheduleImported && entry.Result.Contains("Отказ"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void OwnerJournalExportExcludesForeignEventsAndEscapesCsv()
    {
        var directory = CreateTempDirectory();
        var path = Path.Combine(directory, "anna.csv");
        var adminPath = Path.Combine(directory, "admin.csv");
        try
        {
            var context = new TestContext();
            context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 1m);
            context.System.Feeding.StartManualFeeding(context.Boris, context.BorisPortioner.Id, 1m);
            context.System.Journal.Append(
                context.Anna,
                null,
                "Проверка CSV",
                "Строка; с \"кавычками\" и\nпереносом");

            var exporter = new CsvLogExporter();
            var count = context.System.Journal.ExportCsv(context.Anna, path, exporter);

            var text = File.ReadAllText(path);
            Assert.True(count > 0);
            Assert.StartsWith("\"Время симуляции\";", text);
            Assert.Contains(context.AnnaPortioner.Name, text);
            Assert.DoesNotContain(context.BorisPortioner.Name, text);
            Assert.Contains("\"Строка; с \"\"кавычками\"\" и\nпереносом\"", text);
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 3);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());

            context.System.Journal.ExportCsv(context.Admin, adminPath, exporter);
            var adminText = File.ReadAllText(adminPath);
            Assert.Contains(context.AnnaPortioner.Name, adminText);
            Assert.Contains(context.BorisPortioner.Name, adminText);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void JournalExportCountsAndMassAreNotDuplicated()
    {
        var context = new TestContext();
        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 2m);
        context.System.Feeding.StartManualFeeding(context.Anna, context.AnnaPortioner.Id, 1m);

        Assert.Equal(30m, context.System.TotalDispensedGrams);
        Assert.Equal(2, context.DispenseCompletions().Count);
        Assert.All(context.DispenseCompletions(), entry => Assert.NotNull(entry.DispensedGrams));
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "CatFeederTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
