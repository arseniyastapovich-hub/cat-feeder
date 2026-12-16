using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.Storage;

namespace CatFeeder.Tests;

public sealed class ScheduleAssignmentTests
{
    private static ScheduledFeeding Entry(int hour) => new()
    {
        Day = 1, Time = new TimeOnly(hour, 0), Portions = 1, TargetGrams = 10
    };

    [Fact]
    public void SavingSelectionRemovesOnlyThisScheduleAndKeepsExistingCycle()
    {
        var c = new TestContext();
        var first = c.CreateSchedule(c.Anna, "Первое", 2, Entry(8));
        var second = c.CreateSchedule(c.Anna, "Второе", 1, Entry(9));
        var service = c.System.Schedules;
        service.AssignSchedule(c.Anna, first.Id, new[] { c.AnnaPortioner.Id, c.AnnaAuger.Id });
        var original = service.GetAssignment(c.AnnaPortioner.Id);
        service.SetScheduleAssignments(c.Anna, first.Id, new[] { c.AnnaPortioner.Id });
        Assert.Same(original, service.GetAssignment(c.AnnaPortioner.Id));
        Assert.Null(service.GetAssignment(c.AnnaAuger.Id));
        service.AssignSchedule(c.Anna, second.Id, new[] { c.AnnaAuger.Id });
        service.SetScheduleAssignments(c.Anna, first.Id, Array.Empty<Guid>());
        Assert.Null(service.GetAssignment(c.AnnaPortioner.Id));
        Assert.Equal(second.Id, service.GetAssignment(c.AnnaAuger.Id)!.ScheduleId);
    }

    [Fact]
    public void InvalidSelectionAndAdministratorCannotChangeAssignments()
    {
        var c = new TestContext();
        var schedule = c.CreateSchedule(c.Anna, "Первое", 1, Entry(8));
        var service = c.System.Schedules;
        service.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        Assert.Throws<DomainException>(() => service.SetScheduleAssignments(c.Anna, schedule.Id,
            new[] { c.AnnaAuger.Id, c.BorisPortioner.Id }));
        Assert.Throws<DomainException>(() => service.SetScheduleAssignments(c.Admin, schedule.Id, Array.Empty<Guid>()));
        Assert.Equal(schedule.Id, service.GetAssignment(c.AnnaPortioner.Id)!.ScheduleId);
        Assert.Null(service.GetAssignment(c.AnnaAuger.Id));
    }

    [Fact]
    public void MovingCompletedEntryDoesNotFeedAgainAfterReload()
    {
        var c = new TestContext(new DateTime(2026, 1, 1, 7, 59, 59));
        var schedule = c.CreateSchedule(c.Anna, "Утро", 1, Entry(8));
        c.System.Schedules.AssignSchedule(c.Anna, schedule.Id, new[] { c.AnnaPortioner.Id });
        c.System.Simulation.StepOneSecond();
        var edited = schedule.Feedings.Single().Clone();
        edited.Time = new TimeOnly(9, 0);
        c.System.Schedules.UpdateSchedule(c.Anna, schedule.Id, "Утро", 1, new[] { edited });
        Assert.Equal(new DateTime(2026, 1, 2, 9, 0, 0), c.System.Schedules.GetNextFeeding(c.AnnaPortioner.Id)!.Value.Time);
        var path = Path.GetTempFileName();
        try
        {
            var storage = new JsonStateStorage();
            storage.Save(c.State, path);
            var restored = new CatFeederSystem(storage.Load(path), new JsonScheduleFileStore());
            restored.Simulation.AdvanceSimulation(TimeSpan.FromHours(2));
            Assert.Equal(10m, restored.TotalDispensedGrams);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void AdministratorCanImportAndExportOwnCollectionWithoutManagingFeeders()
    {
        var c = new TestContext();
        var service = c.System.Schedules;
        var ownerSchedule = c.CreateSchedule(c.Anna, "Анна", 1, Entry(8));
        var input = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            service.ExportSchedule(c.Anna, ownerSchedule.Id, input);
            var imported = service.ImportSchedule(c.Admin, input);
            Assert.Contains(imported, service.GetSchedules(c.Admin));
            service.ExportSchedule(c.Admin, imported.Id, output);
            Assert.Equal("Анна", new JsonScheduleFileStore().Read(output).Name);
            Assert.Throws<DomainException>(() => service.ExportSchedule(c.Admin, ownerSchedule.Id, output));
            Assert.Throws<DomainException>(() => service.AssignSchedule(c.Admin, imported.Id, new[] { c.AnnaPortioner.Id }));
            Assert.Empty(c.State.Assignments);
        }
        finally { File.Delete(input); File.Delete(output); }
    }

    [Fact]
    public void ExistingLegacyMassCanBeKeptWhenEditingName()
    {
        var c = new TestContext();
        var schedule = c.CreateSchedule(c.Anna, "Старое", 1, Entry(8));
        schedule.Feedings[0].TargetGrams = 100001.1234m;
        c.System.Schedules.UpdateSchedule(c.Anna, schedule.Id, "Новое имя", 1,
            schedule.Feedings.Select(item => item.Clone()));
        Assert.Equal(100001.1234m, schedule.Feedings.Single().TargetGrams);
        var changed = schedule.Feedings.Single().Clone();
        changed.TargetGrams = 100002m;
        Assert.Throws<DomainException>(() => c.System.Schedules.UpdateSchedule(
            c.Anna, schedule.Id, "Новое имя", 1, new[] { changed }));
    }
}
