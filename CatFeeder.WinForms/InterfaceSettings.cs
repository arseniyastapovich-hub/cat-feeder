using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms;

public static class InterfaceSettings
{
    public static InterfacePreferences Current { get; set; } = new();
    public static event EventHandler? Changed;
    internal static void NotifyChanged() => Changed?.Invoke(null, EventArgs.Empty);

    public static InterfacePreferences For(AppState state, Guid userId)
    {
        state.InterfacePreferences ??= new();
        if (!state.InterfacePreferences.TryGetValue(userId, out var preferences) || preferences is null)
        {
            preferences = new InterfacePreferences
            {
                NotificationsEnabled = !state.ToastPreferences.TryGetValue(userId, out var enabled) || enabled
            };
            state.InterfacePreferences[userId] = preferences;
        }
        preferences.EnabledCategories ??= new();
        preferences.ReadNotificationKeys ??= new();
        return preferences;
    }

    public static bool Allows(AppNotification notification) =>
        Current.NotificationsEnabled && Current.EnabledCategories.Contains(notification.Severity switch
        {
            NotificationSeverity.Critical => NotificationCategory.Critical,
            NotificationSeverity.Warning => NotificationCategory.Warning,
            _ => NotificationCategory.Information
        });

    public static void InitializeNotificationHistory(IEnumerable<AppNotification> notifications)
    {
        if (Current.NotificationHistoryInitialized) return;
        foreach (var notification in notifications.Where(n =>
                     n.Key.StartsWith("journal:", StringComparison.Ordinal) ||
                     n.Key.StartsWith("operation:", StringComparison.Ordinal)))
            Current.ReadNotificationKeys.Add(notification.Key);
        Current.NotificationHistoryInitialized = true;
    }
}
