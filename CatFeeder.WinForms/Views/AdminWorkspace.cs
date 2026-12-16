using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Views;

public sealed class AdminWorkspace : MasterWorkspace
{
    private string? _detailKey;
    public AdminWorkspace(CatFeederSystem system, User user) : base(system, user, "Учётные записи")
    {
        AddAction("Добавить владельца", "register-owner", true);
        AddAction("Добавить кормушку", "add-feeder");
        RefreshData();
    }
    protected override IReadOnlyList<MasterItem> GetItems() => System.State.Users
        .OrderBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
        .Select(u => new MasterItem(u.Id, u.DisplayName, $"{u.Login} · {DisplayNames.Role(u.Role)}",
            $"Кормушек: {System.State.Feeders.Count(f => f.OwnerId == u.Id)}")).ToList();
    private string Key(User u) => $"{u.DisplayName}|{u.Login}|{u.Role}|" +
        string.Join(",", System.State.Feeders.Where(f => f.OwnerId == u.Id).Select(f => f.Name));
    protected override void RenderDetail(Guid? id)
    {
        _detailKey = null;
        var u = System.State.Users.FirstOrDefault(x => x.Id == id);
        if (u is null) { WorkspaceStyle.AddLine(Detail, "Нет учётных записей", 16, 48, true); return; }
        _detailKey = Key(u);
        WorkspaceStyle.AddLine(Detail, u.DisplayName, 20, 44, true);
        WorkspaceStyle.AddLine(Detail, $"Логин   {u.Login}", 12, 36);
        WorkspaceStyle.AddLine(Detail, $"Роль   {DisplayNames.Role(u.Role)}", 12, 36);
        WorkspaceStyle.AddLine(Detail, "Связанные кормушки", 15, 44, true, LapkaTheme.Accent);
        var feeders = System.State.Feeders.Where(f => f.OwnerId == u.Id).ToList();
        if (feeders.Count == 0) WorkspaceStyle.AddLine(Detail, "Кормушки не назначены", 11, 34, false, LapkaTheme.Muted);
        foreach (var f in feeders) WorkspaceStyle.AddLine(Detail, $"{f.Name} · {DisplayNames.FeederTypeName(f.Type)}", 12, 36);
    }
    protected override void UpdateDetail(Guid? id)
    {
        var u = System.State.Users.FirstOrDefault(x => x.Id == id);
        if (u is not null && _detailKey != Key(u)) RenderSelected();
    }
}

public sealed class SimulationWorkspace : UserControl
{
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly Label _clock = WorkspaceStyle.Label("", 31, true, LapkaTheme.Accent);
    private readonly Label _status = WorkspaceStyle.Label("", 13, true);
    private readonly Label _activity = WorkspaceStyle.Label("", 12);
    private readonly Label _next = WorkspaceStyle.Label("", 11, false, LapkaTheme.Muted);
    private readonly Label _speedInfo = WorkspaceStyle.Label("", 11, false, LapkaTheme.Muted);
    private readonly Button _pause;
    private readonly ComboBox _speed = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    private bool _updating;
    public event Action<string, Guid?>? ActionRequested;
    public event Action<int>? SpeedRequested;
    public SimulationWorkspace(CatFeederSystem system, User user)
    {
        _system = system; _user = user; Dock = DockStyle.Fill; BackColor = LapkaTheme.Background;
        var column = WorkspaceStyle.Column(); column.Padding = new Padding(20); WorkspaceStyle.FitColumn(column);
        WorkspaceStyle.AddLine(column, "Ход симуляции", 23, 48, true);
        _clock.Height = 62; _clock.Width = 380; column.Controls.Add(_clock);
        _status.Height = 34; _status.Width = 380; column.Controls.Add(_status);
        _pause = WorkspaceStyle.Button("Пауза", true, () => ActionRequested?.Invoke("pause", null));
        _pause.Enabled = user.Role == UserRole.Administrator; column.Controls.Add(_pause);
        WorkspaceStyle.AddLine(column, "Скорость времени", 15, 40, true);
        _speed.Width = 280; _speed.Font = LapkaTheme.Font(11);
        _speed.BackColor = LapkaTheme.Surface; _speed.ForeColor = LapkaTheme.Text;
        foreach (var option in SimulationSpeeds.All) _speed.Items.Add(option);
        _speed.DisplayMember = nameof(SimulationSpeedOption.Title);
        _speed.Enabled = user.Role == UserRole.Administrator; column.Controls.Add(_speed);
        _speedInfo.Height = 34; _speedInfo.Width = 380; column.Controls.Add(_speedInfo);
        WorkspaceStyle.AddLine(column, "Активность кормушек", 15, 40, true);
        _activity.Height = 40; _activity.Width = 380; column.Controls.Add(_activity);
        WorkspaceStyle.AddLine(column, "Ближайшее кормление", 15, 40, true);
        _next.Height = 40; _next.Width = 380; column.Controls.Add(_next);
        Controls.Add(column);
        _speed.SelectedIndexChanged += (_, _) =>
        {
            if (!_updating && _speed.SelectedItem is SimulationSpeedOption option) SpeedRequested?.Invoke(option.Multiplier);
        };
        RefreshData();
    }
    public void RefreshData()
    {
        if (IsDisposed) return;
        _updating = true;
        try
        {
            var state = _system.State;
            _clock.Text = state.SimulationTime.ToString("dd.MM.yyyy  HH:mm:ss");
            _status.Text = state.SimulationPaused ? "На паузе" : "Симуляция идёт";
            _pause.Text = state.SimulationPaused ? "Продолжить" : "Пауза";
            _speed.SelectedItem = SimulationSpeeds.All.FirstOrDefault(x => x.Multiplier == state.SimulationSpeedMultiplier);
            _speedInfo.Text = SimulationSpeeds.GetTitle(state.SimulationSpeedMultiplier);
            var feeders = _system.Feeders.GetVisibleFeeders(_user);
            int active = feeders.Count(f => f.ActiveFeeding is not null);
            _activity.Text = $"Подают корм {active} из {feeders.Count} устройств";
            var next = feeders.Select(f => (Feeder: f, Next: _system.Schedules.GetNextFeeding(f.Id)))
                .Where(x => x.Next.HasValue).OrderBy(x => x.Next!.Value.Time).FirstOrDefault();
            _next.Text = next.Next is { } n ? $"{n.Time:dd.MM HH:mm} · {next.Feeder.Name} · {n.Feeding.TargetGrams:0.###} г" : "Не запланировано";
        }
        finally { _updating = false; }
    }
}
