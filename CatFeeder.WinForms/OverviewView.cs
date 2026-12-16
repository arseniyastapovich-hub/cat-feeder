using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.WinForms.Visualization;
using System.Drawing.Drawing2D;

namespace CatFeeder.WinForms;

public sealed class OverviewView : UserControl
{
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly Action<Feeder, string> _action;
    private readonly TableLayoutPanel _root, _hero, _lower, _heroText;
    private readonly FeederSceneControl _scene;
    private readonly Label _name, _location, _status, _next, _relative, _position;
    private readonly StoryList _timeline = new(), _stock = new(), _events = new();
    private readonly Button _feed, _refill, _previous, _following;
    private Guid? _selected;
    private bool _ready, _stacked, _layoutCompact;

    public OverviewView(CatFeederSystem system, User user, Action<Feeder, string> action, Action<string> navigate)
    {
        _system = system; _user = user; _action = action;
        BackColor = LapkaTheme.Background;
        Padding = new Padding(24);
        AutoScroll = true;
        _root = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, RowCount = 2, Height = 670 };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 350));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var heroSurface = new HeroSurface { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 16), Padding = new Padding(20) };
        _hero = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = LapkaTheme.AccentLight };
        _hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        _hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        _hero.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _heroText = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, BackColor = LapkaTheme.AccentLight, Margin = Padding.Empty };
        _heroText.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (float h in new[] { 34, 43, 26, 34, 55, 48, 46 }) _heroText.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        var switcher = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        _previous = SmallButton("‹"); _following = SmallButton("›");
        _previous.AccessibleName = "Предыдущая кормушка"; _following.AccessibleName = "Следующая кормушка";
        _position = MakeLabel(9.5f, false, LapkaTheme.Muted);
        _position.AutoSize = false; _position.Width = 108; _position.Height = 30; _position.TextAlign = ContentAlignment.MiddleCenter;
        switcher.Controls.Add(_previous); switcher.Controls.Add(_position); switcher.Controls.Add(_following);
        _previous.Click += (_, _) => SelectRelative(-1); _following.Click += (_, _) => SelectRelative(1);
        _heroText.Controls.Add(switcher, 0, 0);
        _name = MakeLabel(24, true, LapkaTheme.Text); _heroText.Controls.Add(_name, 0, 1);
        _location = MakeLabel(10.5f, false, LapkaTheme.Muted); _heroText.Controls.Add(_location, 0, 2);
        _status = MakeLabel(10.5f, true, LapkaTheme.Accent); _heroText.Controls.Add(_status, 0, 3);
        _next = MakeLabel(17, true, LapkaTheme.Text); _heroText.Controls.Add(_next, 0, 4);
        _relative = MakeLabel(10, false, LapkaTheme.Muted); _heroText.Controls.Add(_relative, 0, 5);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        _feed = new Button { Text = "Покормить", Width = 130, Height = 42 };
        _refill = new Button { Text = "Пополнить", Width = 130, Height = 42 };
        LapkaTheme.StyleButton(_feed, true); LapkaTheme.StyleButton(_refill);
        _feed.Click += (_, _) => Act("Покормить"); _refill.Click += (_, _) => Act("Пополнить");
        actions.Controls.Add(_feed); actions.Controls.Add(_refill); _heroText.Controls.Add(actions, 0, 6);
        actions.Visible = user.Role == UserRole.Owner;
        _scene = new FeederSceneControl { Dock = DockStyle.Fill, BackColor = LapkaTheme.AccentLight, Margin = Padding.Empty };
        _scene.Presentation = ScenePresentation.Hero;
        _hero.Controls.Add(_heroText, 0, 0); _hero.Controls.Add(_scene, 1, 0);
        heroSurface.Controls.Add(_hero); _root.Controls.Add(heroSurface, 0, 0);

        _lower = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        _lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54)); _lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        _lower.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var timeline = Section("Ближайшие кормления", _timeline);
        timeline.Margin = new Padding(0, 0, 20, 0);
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 56)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
        var stockSection = Section("Запасы корма", _stock);
        if (user.Role == UserRole.Owner)
        {
            var refill = new Button { Text = "Пополнить", Width = 96, Height = 30, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            LapkaTheme.StyleButton(refill);
            refill.Click += (_, _) => Act("Пополнить");
            stockSection.Controls.Add(refill);
            void PositionRefill()
            {
                refill.Location = new Point(Math.Max(0, stockSection.ClientSize.Width - refill.Width), 3);
            }
            stockSection.Resize += (_, _) => PositionRefill();
            PositionRefill();
        }
        right.Controls.Add(stockSection, 0, 0);
        var eventsPanel = Section("Последние события", _events);
        var open = new Button { Text = "Вся история", Dock = DockStyle.Bottom, Height = 34 };
        LapkaTheme.StyleButton(open); open.Click += (_, _) => navigate("Журнал");
        eventsPanel.Controls.Add(open); right.Controls.Add(eventsPanel, 0, 1);
        _lower.Controls.Add(timeline, 0, 0); _lower.Controls.Add(right, 1, 0);
        _root.Controls.Add(_lower, 0, 1); Controls.Add(_root);
        _stock.ItemClicked += item => { if (item.Id is Guid id) { _selected = id; RefreshData(); } };
        _timeline.ItemClicked += item => { if (item.Id is Guid id) { _selected = id; RefreshData(); } };
        RefreshData();
    }

    private static Label MakeLabel(float size, bool bold, Color color) => new()
    { Dock = DockStyle.Fill, Margin = Padding.Empty, Font = LapkaTheme.Font(size, bold), ForeColor = color,
      TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private static Button SmallButton(string text)
    {
        var b = new Button { Text = text, Width = 30, Height = 30, Margin = new Padding(0, 0, 3, 0), TabStop = true };
        LapkaTheme.StyleButton(b); b.Padding = Padding.Empty; return b;
    }
    private static Panel Section(string title, StoryList list)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = LapkaTheme.Background, Padding = new Padding(0, 0, 0, 8), Margin = Padding.Empty };
        list.Dock = DockStyle.Fill;
        var heading = new Label { Text = title, Font = LapkaTheme.Font(16, true), ForeColor = LapkaTheme.Text,
            Dock = DockStyle.Top, Height = 38, TextAlign = ContentAlignment.MiddleLeft };
        panel.Controls.Add(list); panel.Controls.Add(heading); return panel;
    }
    private void Act(string action)
    {
        var f = _system.Feeders.GetVisibleFeeders(_user).FirstOrDefault(x => x.Id == _selected);
        if (f is not null) _action(f, action);
    }
    private void SelectRelative(int delta)
    {
        var feeders = _system.Feeders.GetVisibleFeeders(_user).ToList();
        if (feeders.Count == 0) return;
        int index = feeders.FindIndex(f => f.Id == _selected);
        _selected = feeders[(index + delta + feeders.Count) % feeders.Count].Id;
        RefreshData();
    }
    internal static bool NeedsAttention(Feeder f) => f.CapacityGrams <= 0 || f.HopperGrams / f.CapacityGrams <= .2m;
    public void RefreshData()
    {
        var feeders = _system.Feeders.GetVisibleFeeders(_user).ToList();
        if (!feeders.Any(f => f.Id == _selected)) _selected = feeders.FirstOrDefault()?.Id;
        var selected = feeders.FirstOrDefault(f => f.Id == _selected);
        int index = feeders.FindIndex(f => f.Id == _selected);
        _position.Text = feeders.Count == 0 ? "Нет устройств" : $"Кормушка {index + 1} из {feeders.Count}";
        _previous.Enabled = _following.Enabled = feeders.Count > 1;
        _feed.Enabled = _refill.Enabled = selected is not null;
        _name.Text = selected?.Name ?? "Нет кормушек";
        _location.Text = selected is null ? "Устройства появятся после добавления" :
            DisplayNames.FeederTypeName(selected.Type) + (selected.Labels.Count == 0 ? "" : " · " + string.Join(", ", selected.Labels));
        _status.Text = selected is null ? "" : _system.State.SimulationPaused ? "Симуляция на паузе" :
            selected.ActiveFeeding is not null ? "Идёт выдача" : selected.IsHopperEmpty() ? "Бак пуст" :
            NeedsAttention(selected) ? "Мало корма" : "Устройство работает";
        _status.ForeColor = selected is not null && NeedsAttention(selected) ? LapkaTheme.Warning : LapkaTheme.Accent;
        var next = selected is null ? null : _system.Schedules.GetNextFeeding(selected.Id);
        _next.Text = next is null ? "Нет ближайшей выдачи" : $"Кормление в {next.Value.Time:HH:mm}";
        _relative.Text = next is null ? "Назначьте расписание в разделе «Расписания»" :
            $"Через {FormatDelay(next.Value.Time - _system.State.SimulationTime)} · {next.Value.Time:dd.MM}";
        _scene.SetState(selected, _system.State.SimulationPaused);
        var logs = _system.Journal.GetVisibleEntries(_user);
        var upcoming = feeders.SelectMany(f => _system.Schedules.GetUpcomingFeedings(f.Id, 6)
            .Select(n => (Feeder: f, n.Time, n.Feeding))).OrderBy(x => x.Time).Take(6).ToList();
        var completed = logs.Where(e => e.Time.Date == _system.State.SimulationTime.Date &&
                e.Time <= _system.State.SimulationTime && e.FeedingOutcome == FeedingOutcome.Completed &&
                e.FeederId.HasValue)
            .OrderByDescending(e => e.Time).Take(2)
            .Select(e => new StoryEntry($"Выполнено · {e.Time:HH:mm}",
                $"{e.FeederName} · {e.DispensedGrams:0.##} г", "", StoryKind.Feeding, e.FeederId));
        _timeline.SetItems(upcoming.Select((x, i) => new StoryEntry(
            (i == 0 ? "Ближайшее · " : "") + x.Time.ToString(
                x.Time.Date == _system.State.SimulationTime.Date ? "HH:mm" : "dd.MM HH:mm"),
            x.Feeder.Name + " · " + (x.Feeder.Type == FeederType.Portioner
                ? $"{x.Feeding.Portions} порц." : $"{x.Feeding.TargetGrams:0.##} г"),
            "", StoryKind.Feeding, x.Feeder.Id)).Concat(completed));
        _stock.SelectedId = _selected;
        _stock.SetItems(feeders.Select(f =>
        {
            decimal consumed = logs.Where(e => e.FeederId == f.Id && e.Time.Date >= _system.State.SimulationTime.Date.AddDays(-6))
                .Sum(e => e.DispensedGrams ?? 0);
            string forecast = consumed > 0 ? $" · ~{f.HopperGrams / (consumed / 7):0.#} дн." : "";
            float fill = f.CapacityGrams > 0 ? (float)(f.HopperGrams / f.CapacityGrams) : 0;
            return new StoryEntry(f.Name, $"{f.HopperGrams:0.##} г · {fill:P0}{forecast}", "",
                NeedsAttention(f) ? StoryKind.Warning : StoryKind.Stock, f.Id, fill);
        }));
        _events.SetItems(logs.OrderByDescending(e => e.Time).Take(12).Select(e => new StoryEntry(
            FriendlyAction(e), $"{e.Time:dd.MM HH:mm}" + (e.FeederName is null ? "" : " · " + e.FeederName),
            "", e.FeedingOutcome == FeedingOutcome.Failed ? StoryKind.Warning :
            e.FeedingOutcome.HasValue ? StoryKind.Feeding : StoryKind.Event)));
    }
    private static string FriendlyAction(LogEntry e) => e.FeedingOutcome switch
    {
        FeedingOutcome.Completed => "Кормление завершено",
        FeedingOutcome.Partial => "Корм выдан частично",
        FeedingOutcome.Failed => "Кормление не выполнено",
        _ => e.Action
    };
    private static string FormatDelay(TimeSpan span) => span.TotalDays >= 1 ? $"{(int)span.TotalDays} дн. {span.Hours} ч." :
        span.TotalHours >= 1 ? $"{(int)span.TotalHours} ч. {span.Minutes} мин." : $"{Math.Max(0, (int)Math.Ceiling(span.TotalMinutes))} мин.";

    internal void InitializeLayout() { _ready = true; Adapt(); }
    internal void RefreshLayout() { Adapt(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Adapt(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) Adapt(); }
    private void Adapt()
    {
        if (!_ready || _root is null || !Visible) return;
        float scale = DeviceDpi / 96f;
        bool stacked = ClientSize.Width / scale < 850;
        bool compact = InterfaceSettings.Current.Compact;
        if (_stacked == stacked && _layoutCompact == compact) return;
        _stacked = stacked;
        _layoutCompact = compact;
        Padding = new Padding(LogicalToDeviceUnits(compact ? 12 : 24));
        SuspendLayout();
        _hero.SuspendLayout(); _lower.SuspendLayout();
        _hero.Controls.Clear(); _hero.ColumnStyles.Clear(); _hero.RowStyles.Clear();
        _hero.ColumnCount = stacked ? 1 : 2; _hero.RowCount = stacked ? 2 : 1;
        _hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, stacked ? 100 : 42));
        if (!stacked) _hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        _hero.RowStyles.Add(new RowStyle(SizeType.Percent, stacked ? 50 : 100));
        if (stacked) _hero.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _hero.Controls.Add(_heroText, 0, 0); _hero.Controls.Add(_scene, stacked ? 0 : 1, stacked ? 1 : 0);
        var sections = _lower.Controls.Cast<Control>().ToArray();
        _lower.Controls.Clear(); _lower.ColumnStyles.Clear(); _lower.RowStyles.Clear();
        _lower.ColumnCount = stacked ? 1 : 2; _lower.RowCount = stacked ? 2 : 1;
        _lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, stacked ? 100 : 54));
        if (!stacked) _lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        if (stacked) { _lower.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(230))); _lower.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(390))); }
        else _lower.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < sections.Length; i++) _lower.Controls.Add(sections[i], stacked ? 0 : i, stacked ? i : 0);
        _root.RowStyles[0] = new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(stacked ? 610 : compact ? 325 : 350));
        _root.RowStyles[1] = stacked ? new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(630)) : new RowStyle(SizeType.Percent, 100);
        _root.Height = LogicalToDeviceUnits(stacked ? 1240 : compact ? 630 : 670);
        _hero.ResumeLayout(true); _lower.ResumeLayout(true); ResumeLayout(true);
    }
}

public sealed class HeroSurface : Panel
{
    public HeroSurface()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = LapkaTheme.AccentLight;
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(LapkaTheme.Background);
        if (Width < 2 || Height < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = LapkaTheme.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), 22 * DeviceDpi / 96f);
        using var fill = new SolidBrush(LapkaTheme.AccentLight);
        e.Graphics.FillPath(fill, shape);
    }
}
