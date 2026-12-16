using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Views;

public sealed class HistoryWorkspace : UserControl
{
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly TextBox _search = new() { PlaceholderText = "Поиск по событиям", BorderStyle = BorderStyle.FixedSingle };
    private readonly ComboBox _filter = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    private readonly FlowLayoutPanel _list = WorkspaceStyle.Column();
    private readonly DataGridView? _grid;
    private readonly Label _detail = WorkspaceStyle.Label("", 11);
    private string? _key;
    public event Action<string, Guid?>? ActionRequested;
    public HistoryWorkspace(CatFeederSystem system, User user)
    {
        _system = system; _user = user; Dock = DockStyle.Fill; BackColor = LapkaTheme.Background;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var title = WorkspaceStyle.Label("Лента событий", 21, true); title.Dock = DockStyle.Fill;
        root.Controls.Add(title, 0, 0);
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        _search.Width = 210; _search.Height = 32; _search.Font = LapkaTheme.Font(11);
        _filter.Width = 145; _filter.Font = LapkaTheme.Font(11);
        _filter.Items.AddRange(new object[] { "Все события", "Кормление", "Ошибки", "Устройства", "Расписания" });
        _filter.SelectedIndex = 0;
        tools.Controls.Add(_search); tools.Controls.Add(_filter);
        tools.Controls.Add(WorkspaceStyle.Button("Экспорт CSV", false, () => ActionRequested?.Invoke("export-journal", null)));
        root.Controls.Add(tools, 0, 1);
        if (user.Role == UserRole.Administrator)
        {
            var area = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            area.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); area.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            _grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = LapkaTheme.Surface, BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, RowTemplate = { Height = 36 } };
            WorkspaceStyle.StyleGrid(_grid);
            foreach (var name in new[] { "Время", "Кормушка", "Событие", "Результат" }) _grid.Columns.Add(name, name);
            _grid.Columns[3].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.SelectionChanged += (_, _) => { if (_grid.CurrentRow?.Tag is LogEntry entry) _detail.Text = entry.Result; };
            area.Controls.Add(_grid, 0, 0); _detail.Dock = DockStyle.Fill; _detail.AutoEllipsis = true;
            area.Controls.Add(_detail, 0, 1); root.Controls.Add(area, 0, 2);
        }
        else { root.Controls.Add(_list, 0, 2); WorkspaceStyle.FitColumn(_list); }
        Controls.Add(root);
        _search.TextChanged += (_, _) => RefreshData(); _filter.SelectedIndexChanged += (_, _) => RefreshData();
        RefreshData();
    }
    private static bool Error(LogEntry e) => e.OperationSucceeded == false || e.FeedingOutcome == FeedingOutcome.Failed
        || e.Result.StartsWith("Отказ", StringComparison.OrdinalIgnoreCase) || e.Result.StartsWith("Ошибка", StringComparison.OrdinalIgnoreCase);
    public void RefreshData()
    {
        if (IsDisposed) return;
        var q = _search.Text.Trim();
        var entries = _system.Journal.GetVisibleEntries(_user).Where(e =>
            (_filter.SelectedIndex switch
            {
                1 => e.Action.Contains("выдача", StringComparison.OrdinalIgnoreCase),
                2 => Error(e),
                3 => e.FeederId.HasValue,
                4 => e.Action.Contains("расписани", StringComparison.OrdinalIgnoreCase),
                _ => true
            }) && (q.Length == 0 || $"{e.Action} {e.Result} {e.FeederName} {e.UserName}".Contains(q, StringComparison.CurrentCultureIgnoreCase)))
            .OrderByDescending(e => e.Time).ToList();
        string key = string.Join("|", entries.Select(e => e.Id));
        if (_key == key) return;
        _key = key;
        if (_grid is not null)
        {
            _grid.Rows.Clear();
            foreach (var e in entries)
            {
                int i = _grid.Rows.Add(e.Time.ToString("dd.MM.yyyy HH:mm"), e.FeederName ?? "—", e.Action, e.Result);
                _grid.Rows[i].Tag = e;
                if (Error(e)) _grid.Rows[i].DefaultCellStyle.ForeColor = LapkaTheme.Error;
            }
            return;
        }
        _list.SuspendLayout();
        try
        {
            foreach (Control c in _list.Controls.Cast<Control>().ToArray()) c.Dispose();
            if (entries.Count == 0) _list.Controls.Add(new BrandEmptyView("Событий пока нет", "Новые записи появятся после кормления и действий с устройством.", history: true) { Width = Math.Max(200, _list.ClientSize.Width - 24), Height = 300 });
            foreach (var day in entries.GroupBy(e => e.Time.Date))
            {
                WorkspaceStyle.AddLine(_list, day.Key.ToString("dd MMMM yyyy"), 15, 42, true, LapkaTheme.Accent);
                foreach (var e in day)
                {
                    var row = new HistoryEventRow(e, Error(e));
                    var detail = WorkspaceStyle.Label(e.Result, 11, false, LapkaTheme.Muted);
                    detail.Width = row.Width; detail.Height = 0; detail.Visible = false;
                    row.Click += (_, _) =>
                    {
                        detail.Visible = !detail.Visible;
                        detail.Height = detail.Visible ? Math.Max(42, TextRenderer.MeasureText(e.Result, detail.Font,
                            new Size(Math.Max(100, detail.Width), 1000), TextFormatFlags.WordBreak).Height + 12) : 0;
                    };
                    _list.Controls.Add(row); _list.Controls.Add(detail);
                }
            }
        }
        finally { _list.ResumeLayout(); }
    }
}

internal sealed class HistoryEventRow : Control
{
    private readonly LogEntry _entry;
    private readonly bool _error;
    private bool _hover;
    internal HistoryEventRow(LogEntry entry, bool error)
    {
        _entry = entry; _error = error;
        Height = 68; Margin = new Padding(0, 0, 0, 3);
        Cursor = Cursors.Hand; TabStop = true; AccessibleName = $"{entry.Time:HH:mm}, {entry.Action}, {entry.FeederName}";
        AccessibleRole = AccessibleRole.PushButton;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        int d(int n) => (int)Math.Round(n * DeviceDpi / 96f);
        var g = e.Graphics;
        using var fill = new SolidBrush(_hover ? LapkaTheme.AccentLight : LapkaTheme.Surface);
        g.FillRectangle(fill, ClientRectangle);
        using var line = new Pen(LapkaTheme.Border);
        g.DrawLine(line, d(12), Height - 1, Width - d(12), Height - 1);
        using var time = LapkaTheme.Font(11, true);
        using var title = LapkaTheme.Font(12, true);
        using var detail = LapkaTheme.Font(10);
        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, _entry.Time.ToString("HH:mm"), time, new Rectangle(d(14), 0, d(65), Height),
            _error ? LapkaTheme.Error : LapkaTheme.Accent, flags);
        int left = d(85), width = Math.Max(0, Width - left - d(20));
        TextRenderer.DrawText(g, _entry.Action, title, new Rectangle(left, d(7), width, d(28)), LapkaTheme.Text, flags);
        TextRenderer.DrawText(g, (_entry.FeederName is null ? "" : _entry.FeederName + " · ") + _entry.Result,
            detail, new Rectangle(left, d(35), width, d(24)), LapkaTheme.Muted, flags);
        if (Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4));
    }
}


