namespace CatFeeder.Core.Models;

public enum NotificationCategory { Information, Warning, Critical }

public sealed class InterfacePreferences
{
    public bool AnimationsEnabled { get; set; } = true;
    public bool ReduceMotion { get; set; }
    public bool Compact { get; set; }
    public bool NotificationsEnabled { get; set; } = true;
    public HashSet<NotificationCategory> EnabledCategories { get; set; } = new()
    {
        NotificationCategory.Information, NotificationCategory.Warning, NotificationCategory.Critical
    };
    public HashSet<string> ReadNotificationKeys { get; set; } = new();
    public bool NotificationHistoryInitialized { get; set; }
}
