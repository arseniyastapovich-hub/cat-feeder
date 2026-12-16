using CatFeeder.Core.Models;
using CatFeeder.Storage;

namespace CatFeeder.Tests;

public sealed class InterfacePreferencesTests
{
    [Fact]
    public void PreferencesSurviveStoragePerUser()
    {
        var context = new TestContext();
        var preferences = new InterfacePreferences
        {
            AnimationsEnabled = false,
            ReduceMotion = true,
            Compact = true,
            NotificationsEnabled = false,
            EnabledCategories = new() { NotificationCategory.Critical },
            ReadNotificationKeys = new() { "journal:example" },
            NotificationHistoryInitialized = true
        };
        context.State.InterfacePreferences[context.Anna.Id] = preferences;
        var directory = Path.Combine(Path.GetTempPath(), "lapka-preferences-" + Guid.NewGuid());
        var path = Path.Combine(directory, "state.json");
        try
        {
            var storage = new JsonStateStorage();
            storage.Save(context.State, path);
            var loaded = storage.Load(path);
            var actual = loaded.InterfacePreferences[context.Anna.Id];
            Assert.False(actual.AnimationsEnabled);
            Assert.True(actual.ReduceMotion);
            Assert.True(actual.Compact);
            Assert.False(actual.NotificationsEnabled);
            Assert.Equal(new[] { NotificationCategory.Critical }, actual.EnabledCategories);
            Assert.Contains("journal:example", actual.ReadNotificationKeys);
            Assert.True(actual.NotificationHistoryInitialized);
            Assert.False(loaded.InterfacePreferences.ContainsKey(context.Boris.Id));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DefaultsEnableAllCategoriesAndMotion()
    {
        var preferences = new InterfacePreferences();
        Assert.True(preferences.AnimationsEnabled);
        Assert.False(preferences.ReduceMotion);
        Assert.False(preferences.Compact);
        Assert.True(preferences.NotificationsEnabled);
        Assert.Equal(Enum.GetValues<NotificationCategory>().Length, preferences.EnabledCategories.Count);
    }
}
