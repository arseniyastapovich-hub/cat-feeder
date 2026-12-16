using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Views;

public sealed class FeederMonitor : UserControl
{
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        BackgroundColor = LapkaTheme.Surface, BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowTemplate = { Height = 42 } };
    public event Action<string, Guid?>? ActionRequested;
    public FeederMonitor(CatFeederSystem system, User user)
    {
        _system = system; _user = user; Dock = DockStyle.Fill; BackColor = LapkaTheme.Background;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 250)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var title = WorkspaceStyle.Label("Мониторинг устройств", 21, true); title.Dock = DockStyle.Fill; root.Controls.Add(title, 0, 0);
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill };
        tools.Controls.Add(WorkspaceStyle.Button("Добавить кормушку", true, () => ActionRequested?.Invoke("add-feeder", null)));
        root.Controls.Add(tools, 0, 1);
        WorkspaceStyle.StyleGrid(_grid);
        foreach (var name in new[] { "Кормушка", "Тип", "Владелец", "Бак, г", "Миска, г", "Статус", "Расписание", "Далее" }) _grid.Columns.Add(name, name);
        foreach (DataGridViewColumn col in _grid.Columns) col.MinimumWidth = 105;
        root.Controls.Add(_grid, 0, 2);
        var detail = WorkspaceStyle.Label("", 13, false, LapkaTheme.Muted);
        detail.Dock = DockStyle.Fill; detail.Padding = new Padding(0, 16, 0, 0);
        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.CurrentRow?.Tag is not Guid id) { detail.Text = ""; return; }
            var f = _system.State.Feeders.FirstOrDefault(x => x.Id == id);
            if (f is not null) detail.Text = $"{f.Name}   ·   Миска {f.BowlGrams:0.##} г   ·   Бак {f.HopperGrams:0.##} из {f.CapacityGrams:0.##} г";
        };
        root.Controls.Add(detail, 0, 3); Controls.Add(root); RefreshData();
    }
    public void RefreshData()
    {
        if (IsDisposed) return;
        var feeders = _system.Feeders.GetVisibleFeeders(_user);
        var old = _grid.CurrentRow?.Tag as Guid?;
        if (_grid.Rows.Count != feeders.Count || !_grid.Rows.Cast<DataGridViewRow>().Select(r => r.Tag).SequenceEqual(feeders.Select(f => (object)f.Id)))
        {
            _grid.Rows.Clear();
            foreach (var f in feeders) { int i = _grid.Rows.Add(); _grid.Rows[i].Tag = f.Id; }
            if (old is { } id)
                foreach (DataGridViewRow row in _grid.Rows) if (row.Tag is Guid g && g == id) { _grid.CurrentCell = row.Cells[0]; break; }
        }
        for (int i = 0; i < feeders.Count; i++)
        {
            var f = feeders[i]; var next = _system.Schedules.GetNextFeeding(f.Id);
            object[] values = { f.Name, DisplayNames.FeederTypeName(f.Type), _system.State.Users.FirstOrDefault(u => u.Id == f.OwnerId)?.DisplayName ?? "—",
                $"{f.HopperGrams:0.#} / {f.CapacityGrams:0.#}", $"{f.BowlGrams:0.#}",
                f.ActiveFeeding is not null ? "Подача" : f.IsHopperEmpty() ? "Бак пуст" : "Ожидание",
                _system.Schedules.GetAssignedScheduleName(f.Id) ?? "—", next is { } n ? n.Time.ToString("dd.MM HH:mm") : "—" };
            for (int j = 0; j < values.Length; j++) if (!Equals(_grid.Rows[i].Cells[j].Value, values[j])) _grid.Rows[i].Cells[j].Value = values[j];
        }
    }
}
