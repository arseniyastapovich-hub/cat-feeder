using System.Drawing.Drawing2D;
using CatFeeder.Core.Analytics;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.WinForms.Views;

namespace CatFeeder.WinForms.Analytics;

public sealed class EditorialAnalyticsView : UserControl
{
    private sealed record Choice(Guid? Id, string Name) { public override string ToString() => Name; }
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly ComboBox _feeder = Combo();
    private readonly ComboBox _owner = Combo();
    private readonly DateTimePicker _from = DateInput(), _through = DateInput();
    private readonly Label _total = WorkspaceStyle.Label("", 26, true, LapkaTheme.Accent);
    private readonly Label _summary = WorkspaceStyle.Label("", 11, false, LapkaTheme.Muted);
    private readonly Label _forecast = WorkspaceStyle.Label("", 12, true);
    private readonly Label _source = WorkspaceStyle.Label("", 11);
    private readonly Label _basis = WorkspaceStyle.Label("", 10, false, LapkaTheme.Muted);
    private readonly EditorialChart _chart = new();
    private readonly List<Button> _periodButtons = new();
    private bool _updating;
    private int _days = 7;

    public EditorialAnalyticsView(CatFeederSystem system, User user)
    {
        _system = system; _user = user; Dock = DockStyle.Fill; BackColor = LapkaTheme.Background;
        AutoScroll = true;
        var root = new TableLayoutPanel { Dock = DockStyle.Top, Height = 690, Padding = new Padding(20), ColumnCount = 1, RowCount = 8 };
        foreach (int h in new[] { 48, 48, 46, 70, 38 }) root.RowStyles.Add(new RowStyle(SizeType.Absolute, h)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); SizeChanged += (_, _) => root.Height = Math.Max(690, ClientSize.Height);
        var heading = WorkspaceStyle.Label("Выдача корма", 21, true); heading.Dock = DockStyle.Fill;
        root.Controls.Add(heading, 0, 0);
        var periods = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        foreach (var (name, days) in new[] { ("Сегодня", 1), ("7 дней", 7), ("30 дней", 30), ("Период", 0) })
        {
            var b = new Button { Text = name, Width = 90, Height = 36, Margin = new Padding(0, 0, 2, 0) };
            LapkaTheme.StyleButton(b, days == 7); b.Padding = Padding.Empty;
            b.Click += (_, _) => { _days = days; UpdateButtons(); RefreshData(); };
            _periodButtons.Add(b); periods.Controls.Add(b);
        }
        root.Controls.Add(periods, 0, 1);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        _feeder.Width = 180; _owner.Width = 150; _from.Width = _through.Width = 115;
        filters.Controls.Add(_feeder);
        if (user.Role == UserRole.Administrator) filters.Controls.Add(_owner);
        filters.Controls.Add(_from); filters.Controls.Add(_through);
        root.Controls.Add(filters, 0, 2);
        var lead = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        lead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42)); lead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        _total.Dock = DockStyle.Fill; _summary.Dock = DockStyle.Fill;
        lead.Controls.Add(_total, 0, 0); lead.Controls.Add(_summary, 1, 0);
        root.Controls.Add(lead, 0, 3);
        var chartTitle = WorkspaceStyle.Label("Динамика выдачи, г", 16, true); chartTitle.Dock = DockStyle.Fill;
        root.Controls.Add(chartTitle, 0, 4);
        _chart.Dock = DockStyle.Fill; root.Controls.Add(_chart, 0, 5);
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = LapkaTheme.AccentLight, Padding = new Padding(10, 0, 10, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45)); bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        _forecast.Dock = _source.Dock = DockStyle.Fill;
        bottom.Controls.Add(_forecast, 0, 0); bottom.Controls.Add(_source, 1, 0); root.Controls.Add(bottom, 0, 6);
        _basis.Dock = DockStyle.Fill; root.Controls.Add(_basis, 0, 7);
        Controls.Add(root);
        _feeder.SelectedIndexChanged += (_, _) => { if (!_updating) RefreshData(); };
        _owner.SelectedIndexChanged += (_, _) => { if (!_updating) RefreshData(); };
        _from.ValueChanged += (_, _) => DateChanged(_from);
        _through.ValueChanged += (_, _) => DateChanged(_through);
        UpdateButtons(); RefreshData();
    }
    private static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
        BackColor = LapkaTheme.Surface, ForeColor = LapkaTheme.Text, Font = LapkaTheme.Font(10) };
    private static DateTimePicker DateInput() => new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy" };
    private void UpdateButtons()
    {
        for (int i = 0; i < _periodButtons.Count; i++)
        {
            bool active = new[] { 1, 7, 30, 0 }[i] == _days;
            LapkaTheme.StyleButton(_periodButtons[i], active); _periodButtons[i].Padding = Padding.Empty;
        }
        _from.Enabled = _through.Enabled = _days == 0;
    }
    private void DateChanged(DateTimePicker changed)
    {
        if (_updating || _days != 0) return;
        _updating = true;
        if (_from.Value > _through.Value)
        {
            if (changed == _from) _through.Value = _from.Value; else _from.Value = _through.Value;
        }
        _updating = false; RefreshData();
    }
    private static Guid? Id(ComboBox c) => (c.SelectedItem as Choice)?.Id;
    private static void Choices(ComboBox c, IEnumerable<Choice> choices)
    {
        var old = Id(c); var all = choices.ToArray();
        if (c.Items.Cast<Choice>().SequenceEqual(all)) return;
        c.BeginUpdate(); c.Items.Clear(); c.Items.AddRange(all.Cast<object>().ToArray());
        c.SelectedIndex = Math.Max(0, Array.FindIndex(all, x => x.Id == old)); c.EndUpdate();
    }
    public void RefreshData()
    {
        if (_updating || IsDisposed) return;
        _updating = true;
        try
        {
            if (_days > 0)
            {
                var today = _system.State.SimulationTime.Date;
                _from.Value = today.AddDays(1 - _days); _through.Value = today;
            }
            if (_user.Role == UserRole.Administrator)
                Choices(_owner, new[] { new Choice(null, "Все владельцы") }.Concat(_system.State.Users.Where(u => u.Role == UserRole.Owner).Select(u => new Choice(u.Id, u.DisplayName))));
            var owner = _user.Role == UserRole.Administrator ? Id(_owner) : null;
            Choices(_feeder, new[] { new Choice(null, "Все кормушки") }.Concat(_system.Feeders.GetVisibleFeeders(_user)
                .Where(f => !owner.HasValue || f.OwnerId == owner).Select(f => new Choice(f.Id, f.Name))));
            var filter = new AnalyticsFilter(DateOnly.FromDateTime(_from.Value), DateOnly.FromDateTime(_through.Value), Id(_feeder), owner);
            var report = FeedingAnalytics.Build(_system, _user, filter);
            int days = filter.Through.DayNumber - filter.From.DayNumber + 1;
            _total.Text = $"{report.TotalGrams:0.#} г";
            _summary.Text = $"Выдано за период · {report.FeedingCount} выдач\nВ среднем {report.TotalGrams / Math.Max(1, days):0.#} г/день";
            _forecast.Text = report.EarliestExhaustionDays is { } left ? $"Первый пустой бак · {left:0.#} дн." : $"В баках {report.RemainingHopperGrams:0.#} г";
            _source.Text = $"Вручную {report.ManualGrams:0.#} г   ·   По расписанию {report.ScheduledGrams:0.#} г";
            _basis.Text = report.Forecast is { } f ? $"Прогноз на 7 дней: {f.NextSevenDaysGrams:0.#} г · по данным {f.BasisFrom:dd.MM}–{f.BasisThrough:dd.MM}" : "Для прогноза нужна история выдач.";
            _chart.SetData(filter, report.Days);
        }
        finally { _updating = false; }
    }
}

internal sealed class EditorialChart : Control
{
    private readonly ToolTip _tip = new();
    private AnalyticsFilter? _filter;
    private IReadOnlyList<DailyDispensing> _days = Array.Empty<DailyDispensing>();
    private decimal[] _values = Array.Empty<decimal>();
    private int _bucket = 1;
    private Rectangle _plot;
    private int _hover = -1;
    internal EditorialChart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = LapkaTheme.Surface; AccessibleName = "Выдача корма по дням";
    }
    internal void SetData(AnalyticsFilter filter, IReadOnlyList<DailyDispensing> days)
    {
        if (_filter == filter && _days.SequenceEqual(days)) return;
        _filter = filter; _days = days; _hover = -1; Rebucket(); Invalidate();
    }
    private int D(int n) => (int)Math.Round(n * DeviceDpi / 96f);
    private void Rebucket()
    {
        if (_filter is null) return;
        int span = _filter.Through.DayNumber - _filter.From.DayNumber + 1;
        int max = Math.Max(1, (Width - D(90)) / D(24));
        _bucket = Math.Max(1, (int)Math.Ceiling((double)span / max));
        _values = new decimal[(span - 1) / _bucket + 1];
        foreach (var day in _days)
        {
            int i = (day.Date.DayNumber - _filter.From.DayNumber) / _bucket;
            if (i >= 0 && i < _values.Length) _values[i] += day.Grams;
        }
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Rebucket(); }
    private static decimal NiceCeiling(decimal value)
    {
        if (value <= 0) return 4;
        decimal step = value / 4, magnitude = 1;
        while (step > magnitude) magnitude *= 10;
        while (step < magnitude / 10) magnitude /= 10;
        decimal unit = step <= magnitude / 5 ? magnitude / 5 : step <= magnitude / 2 ? magnitude / 2 : magnitude;
        return unit * 4;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_filter is null || Width < D(100) || Height < D(80)) return;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        _plot = new Rectangle(D(58), D(18), Width - D(78), Height - D(55));
        decimal top = NiceCeiling(_values.Length > 0 ? _values.Max() : 0);
        using var grid = new Pen(LapkaTheme.Border);
        for (int i = 0; i <= 4; i++)
        {
            int y = _plot.Bottom - _plot.Height * i / 4;
            g.DrawLine(grid, _plot.Left, y, _plot.Right, y);
            TextRenderer.DrawText(g, $"{top * i / 4:0.##}", Font, new Rectangle(0, y - D(12), D(50), D(24)), LapkaTheme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        if (_values.Length == 0) return;
        float slot = (float)_plot.Width / _values.Length;
        using var bar = new SolidBrush(LapkaTheme.Accent);
        using var highlight = new SolidBrush(LapkaTheme.Warm);
        for (int i = 0; i < _values.Length; i++)
        {
            if (_values[i] <= 0) continue;
            float h = (float)(_values[i] / top) * _plot.Height;
            float w = Math.Max(2, slot * .58f), x = _plot.Left + slot * i + (slot - w) / 2;
            g.FillRectangle(i == _hover ? highlight : bar, x, _plot.Bottom - h, w, h);
        }
        int labels = Math.Min(5, _values.Length);
        for (int j = 0; j < labels; j++)
        {
            int i = labels == 1 ? 0 : (int)Math.Round(j * (_values.Length - 1.0) / (labels - 1));
            int x = _plot.Left + (int)(slot * (i + .5f));
            var r = new Rectangle(Math.Clamp(x - D(31), 0, Math.Max(0, Width - D(62))), _plot.Bottom + D(4), D(62), D(24));
            TextRenderer.DrawText(g, _filter.From.AddDays(i * _bucket).ToString("dd.MM"), Font, r, LapkaTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        if (_days.Count == 0) TextRenderer.DrawText(g, "За период выдач нет", Font, _plot, LapkaTheme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_filter is null || !_plot.Contains(e.Location) || _values.Length == 0) return;
        int i = Math.Clamp((e.X - _plot.Left) * _values.Length / Math.Max(1, _plot.Width), 0, _values.Length - 1);
        if (i == _hover) return;
        _hover = i;
        var date = _filter.From.AddDays(i * _bucket);
        _tip.SetToolTip(this, $"{date:dd.MM.yyyy}{(_bucket > 1 ? $" · до {_filter.From.AddDays(Math.Min(_filter.Through.DayNumber - _filter.From.DayNumber, (i + 1) * _bucket - 1)):dd.MM}" : "")} · {_values[i]:0.##} г");
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void Dispose(bool disposing) { if (disposing) _tip.Dispose(); base.Dispose(disposing); }
}

