namespace CatFeeder.Core.Models;

public static class LogActions
{
    public const string Login = "Вход";
    public const string Logout = "Выход";
    public const string RegisterOwner = "Регистрация владельца";
    public const string AddFeeder = "Добавление кормушки";
    public const string ChangeLabels = "Изменение меток";
    public const string Replenish = "Пополнение бака";
    public const string ChangeSpeed = "Изменение скорости";
    public const string ScheduleCreated = "Создание расписания";
    public const string ScheduleUpdated = "Изменение расписания";
    public const string ScheduleImported = "Импорт расписания";
    public const string ScheduleExported = "Экспорт расписания";
    public const string ScheduleAssigned = "Назначение расписания";
    public const string ManualFeeding = "Ручная выдача";
    public const string AutomaticFeeding = "Автоматическая выдача";
    public const string HopperSensor = "Датчик бака";
    public const string BowlSensor = "Датчик миски";
    public const string ExportJournal = "Экспорт журнала";
    public const string AccessDenied = "Доступ";
    public const string System = "Система";
    public const string SaveState = "Сохранение состояния";
}
