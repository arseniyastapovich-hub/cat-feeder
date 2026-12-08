namespace CatFeeder.Core.Models;

public static class DisplayNames
{
    public static string Role(UserRole role)
    {
        return role == UserRole.Administrator ? "Администратор" : "Владелец";
    }

    public static string FeederTypeName(FeederType type)
    {
        return type == FeederType.Auger ? "Шнек и весы" : "Дозатор";
    }

    public static string FeedingStateName(FeedingState state)
    {
        return state == FeedingState.Dispensing ? "Подача корма" : "Ожидание";
    }
}
