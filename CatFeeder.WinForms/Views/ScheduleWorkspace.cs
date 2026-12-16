using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Views;

public sealed class ScheduleWorkspace : MasterWorkspace
{
    private string? _detailKey;
    public ScheduleWorkspace(CatFeederSystem system, User user) : base(system, user, "Планировщик кормлений")
    {
        if (user.Role == UserRole.Owner)
        {
            AddAction("Создать расписание", "new-schedule", true);
            AddAction("Импорт", "import-schedule");
        }
        RefreshData();
    }
    protected override IReadOnlyList<MasterItem> GetItems() => System.Schedules.GetSchedules(User)
        .Select(s => new MasterItem(s.Id, s.Name, $"Цикл · {s.CycleDays} дн.", $"Кормлений: {s.Feedings.Count} · Устройств: {System.Schedules.GetAssignedFeederCount(s.Id)}")).ToList();
    private string Key(Schedule s) => s.Name + "|" + s.CycleDays + "|" +
        string.Join(";", s.Feedings.Select(f => $"{f.Day}:{f.Time}:{f.TargetGrams}:{f.Portions}")) + "|" +
        string.Join(",", System.State.Assignments.Where(a => a.ScheduleId == s.Id).Select(a => a.FeederId));
    protected override void RenderDetail(Guid? id)
    {
        _detailKey = null;
        if (id is null)
        {
            WorkspaceStyle.AddLine(Detail, "Нет сохранённых расписаний", 19, 52, true);
            WorkspaceStyle.AddLine(Detail, "Создайте расписание или импортируйте файл JSON.", 11, 40, false, LapkaTheme.Muted);
            return;
        }
        var s = System.Schedules.GetSchedules(User).FirstOrDefault(x => x.Id == id.Value);
        if (s is null) return;
        _detailKey = Key(s);
        WorkspaceStyle.AddLine(Detail, s.Name, 20, 42, true);
        WorkspaceStyle.AddLine(Detail, $"Цикл {s.CycleDays} дн. · {s.Feedings.Count} кормлений", 11, 30, false, LapkaTheme.Muted);
        var actions = new FlowLayoutPanel { Height = 50, Width = Math.Max(180, Detail.ClientSize.Width - 24), WrapContents = false, Margin = new Padding(0, 8, 0, 8) };
        if (User.Role == UserRole.Owner) actions.Controls.Add(WorkspaceStyle.Button("Изменить", true, () => Request("edit-schedule", id)));
        if (User.Role == UserRole.Owner) actions.Controls.Add(WorkspaceStyle.Button("Назначить", false, () => Request("assign-schedule", id)));
        actions.Controls.Add(WorkspaceStyle.Button("Экспорт", false, () => Request("export-schedule", id)));
        Detail.Controls.Add(actions);
        for (int day = 1; day <= s.CycleDays; day++)
        {
            var events = s.Feedings.Where(f => f.Day == day).OrderBy(f => f.Time).ToList();
            WorkspaceStyle.AddLine(Detail, $"День {day}   ·   {events.Sum(f => f.TargetGrams):0.###} г", 15, 42, true, LapkaTheme.Accent);
            if (events.Count == 0) WorkspaceStyle.AddLine(Detail, "Кормлений нет", 11, 32, false, LapkaTheme.Muted);
            foreach (var f in events)
            {
                var line = new ScheduleTimelineRow(f)
                {
                    Width = Math.Max(150, Detail.ClientSize.Width - 24)
                };
                Detail.Controls.Add(line);
            }
        }
        var names = System.State.Assignments.Where(a => a.ScheduleId == s.Id)
            .Select(a => System.State.Feeders.FirstOrDefault(f => f.Id == a.FeederId)?.Name)
            .Where(n => n is not null).ToArray();
        WorkspaceStyle.AddLine(Detail, "Назначенные кормушки", 14, 38, true);
        WorkspaceStyle.AddLine(Detail, names.Length == 0 ? "Пока не назначено" : string.Join(", ", names), 11, 36, false, LapkaTheme.Muted);
    }
    protected override void UpdateDetail(Guid? id)
    {
        if (id is null) return;
        var s = System.Schedules.GetSchedules(User).FirstOrDefault(x => x.Id == id.Value);
        if (s is not null && _detailKey != Key(s)) RenderSelected();
    }
}

