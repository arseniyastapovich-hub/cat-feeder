using System.Drawing;
using System.Drawing.Drawing2D;
using CatFeeder.Core.Analytics;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Analytics;

internal static class AnalyticsColors
{
    internal static readonly Color Background = LapkaTheme.Background;
    internal static readonly Color White = LapkaTheme.Surface;
    internal static readonly Color Text = LapkaTheme.Text;
    internal static readonly Color Muted = LapkaTheme.Muted;
    internal static readonly Color Green = Color.FromArgb(85, 112, 54);
    internal static readonly Color DarkGreen = Color.FromArgb(57, 78, 35);
    internal static readonly Color Pale = Color.FromArgb(239, 241, 229);
    internal static readonly Color Orange = Color.FromArgb(250, 128, 79);
}

public sealed class AnalyticsView : UserControl
{
    private sealed record Choice(Guid? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly DateTimePicker _from = MakeDatePicker();
    private readonly DateTimePicker _through = MakeDatePicker();
    private readonly ComboBox _feeder = MakeCombo();
    private readonly ComboBox _owner = MakeCombo();
    private readonly Label _total = MakeValue();
    private readonly Label _forecast = MakeValue();
    private readonly Label _stock = MakeValue();
    private readonly Label _untilEmpty = MakeValue();
    private readonly Label _statistics = new() { Dock = DockStyle.Fill, ForeColor = AnalyticsColors.Text, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly DataGridView _comparison = new();
    private IReadOnlyList<FeederAnalytics> _lastComparison = Array.Empty<FeederAnalytics>();
    private readonly Label _basis = new() { Dock = DockStyle.Fill, ForeColor = AnalyticsColors.Muted, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly DailyChart _daily = new();
    private readonly SourceChart _sources = new();
    private bool _updating;
    private bool _followToday = true;
    private int _periodDays = 7;
    private TableLayoutPanel? _root;

    public AnalyticsView(CatFeederSystem system, User user)
    {
        _system = system;
        _user = user;
        Dock = DockStyle.Fill;
        BackColor = AnalyticsColors.Background;
        ForeColor = AnalyticsColors.Text;
        Font = new Font("Segoe UI", 9F);
        var today = system.State.SimulationTime.Date;
        _from.Value = ClampDate(today.AddDays(-6));
        _through.Value = ClampDate(today);

        var root = _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 7,
            BackColor = AnalyticsColors.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        var title = new Label
        {
            Text = "Статистика выдачи", Font = new Font("Segoe UI", 19F, FontStyle.Bold),
            ForeColor = AnalyticsColors.Text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(title, 0, 0);
        var filters = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = user.Role == UserRole.Administrator ? 4 : 3, RowCount = 1, Margin = new Padding(0) };
        AddFilter(filters, 0, "С даты", _from);
        AddFilter(filters, 1, "По дату", _through);
        AddFilter(filters, 2, "Кормушка", _feeder);
        if (user.Role == UserRole.Administrator) AddFilter(filters, 3, "Владелец", _owner);
        root.Controls.Add(filters, 0, 1);
        var periods = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        foreach (var (caption, days) in new[] { ("Сегодня", 1), ("7 дней", 7), ("30 дней", 30) })
        {
            var button = new Button { Text = caption, Width = 90, Height = 30 };
            LapkaTheme.StyleButton(button); button.Padding = Padding.Empty;
            button.Click += (_, _) => { _periodDays = days; _followToday = true; RefreshData(); };
            periods.Controls.Add(button);
        }
        root.Controls.Add(periods, 0, 2);

        var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
        for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        cards.Controls.Add(MakeCard("Выдано за период", _total), 0, 0);
        cards.Controls.Add(MakeCard("В баках сейчас", _stock), 1, 0);
        cards.Controls.Add(MakeCard("Прогноз на 7 дней", _forecast), 2, 0);
        cards.Controls.Add(MakeCard("Первый пустой бак", _untilEmpty), 3, 0);
        root.Controls.Add(cards, 0, 3);
        _statistics.Padding = new Padding(2, 0, 0, 0);
        root.Controls.Add(_statistics, 0, 4);

        var charts = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 10, 0, 0) };
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        _daily.Dock = DockStyle.Fill;
        _daily.Margin = new Padding(0, 0, 8, 0);
        _sources.Dock = DockStyle.Fill;
        _sources.Margin = new Padding(0);
        charts.Controls.Add(_daily, 0, 0);
        charts.Controls.Add(_sources, 1, 0);
        var tabs = new TabControl { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
        var chartPage = new TabPage("Графики") { BackColor = AnalyticsColors.Background };
        var comparePage = new TabPage("Сравнение кормушек") { BackColor = AnalyticsColors.White };
        chartPage.Controls.Add(charts);
        ConfigureComparison();
        comparePage.Controls.Add(_comparison);
        tabs.TabPages.Add(chartPage);
        tabs.TabPages.Add(comparePage);
        root.Controls.Add(tabs, 0, 5);
        _basis.Padding = new Padding(2, 4, 0, 0);
        root.Controls.Add(_basis, 0, 6);
        Controls.Add(root);

        _from.ValueChanged += (_, _) => DateChanged(_from);
        _through.ValueChanged += (_, _) => DateChanged(_through);
        _owner.SelectedIndexChanged += (_, _) => { if (!_updating) RefreshData(); };
        _feeder.SelectedIndexChanged += (_, _) => { if (!_updating) RefreshData(); };
        RefreshData();
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); AdaptLayout(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) AdaptLayout(); }
    private void AdaptLayout()
    {
        if (_root is null || !IsHandleCreated || FindForm() is not MainForm main || !main.LayoutReady) return;
        int minimum = LogicalToDeviceUnits(640);
        bool scroll = ClientSize.Height < minimum;
        AutoScroll = scroll;
        _root.Dock = scroll ? DockStyle.Top : DockStyle.Fill;
        if (scroll) { _root.Height = minimum; AutoScrollMinSize = new Size(0, minimum); }
        else AutoScrollMinSize = Size.Empty;
    }

    private static DateTimePicker MakeDatePicker() => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Dock = DockStyle.Fill
    };

    private static ComboBox MakeCombo() => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
        FlatStyle = FlatStyle.Flat, BackColor = AnalyticsColors.White, ForeColor = AnalyticsColors.Text
    };

    private static Label MakeValue() => new()
    {
        Dock = DockStyle.Fill, Font = new Font("Segoe UI", 16F, FontStyle.Bold),
        ForeColor = AnalyticsColors.DarkGreen, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
    };

    private void ConfigureComparison()
    {
        _comparison.Dock = DockStyle.Fill;
        _comparison.ReadOnly = true;
        _comparison.AllowUserToAddRows = false;
        _comparison.AllowUserToDeleteRows = false;
        _comparison.AllowUserToResizeRows = false;
        _comparison.RowHeadersVisible = false;
        _comparison.BackgroundColor = AnalyticsColors.White;
        _comparison.BorderStyle = BorderStyle.None;
        _comparison.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        _comparison.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _comparison.EnableHeadersVisualStyles = false;
        _comparison.ColumnHeadersDefaultCellStyle.BackColor = AnalyticsColors.Pale;
        _comparison.ColumnHeadersDefaultCellStyle.ForeColor = AnalyticsColors.Text;
        foreach (var name in new[] { "Кормушка", "Владелец", "Выдано, г", "Ручные", "Авто", "Успешные", "Частичные", "Неудачные", "Неизвестные", "Бак, г", "Миска, г", "Средняя, г", "Расход, г/день", "До пустого бака, дн." })
            _comparison.Columns.Add(name, name);
        foreach (int i in new[] { 2, 9, 10, 11, 12, 13 })
        {
            _comparison.Columns[i].DefaultCellStyle.Format = "0.##";
            _comparison.Columns[i].DefaultCellStyle.NullValue = "—";
        }
    }

    private void UpdateComparison(AnalyticsReport report)
    {
        if (_lastComparison.SequenceEqual(report.Feeders)) return;
        _lastComparison = report.Feeders;
        var owners = _system.State.Users.Where(u => u.Role == UserRole.Owner).ToDictionary(u => u.Id, u => u.DisplayName);
        _comparison.Rows.Clear();
        foreach (var f in report.Feeders)
        {
            _comparison.Rows.Add(f.Name, owners.GetValueOrDefault(f.OwnerId, "—"), f.TotalGrams,
                f.ManualCount, f.ScheduledCount, f.Outcomes.Completed, f.Outcomes.Partial, f.Outcomes.Failed,
                f.Outcomes.Unknown, f.HopperGrams, f.BowlGrams,
                f.TotalGrams > 0m ? f.AverageGrams : null, f.DailyRateGrams, f.DaysUntilEmpty);
        }
    }

    private static void AddFilter(TableLayoutPanel parent, int column, string name, Control input)
    {
        parent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / parent.ColumnCount));
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 10, 5) };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(new Label { Text = name, Dock = DockStyle.Fill, ForeColor = AnalyticsColors.Muted, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        panel.Controls.Add(input, 0, 1);
        parent.Controls.Add(panel, column, 0);
    }

    private static Panel MakeCard(string title, Label value)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AnalyticsColors.White, Padding = new Padding(12, 8, 8, 8), Margin = new Padding(0, 0, 8, 0) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, ForeColor = AnalyticsColors.Muted, AutoEllipsis = true }, 0, 0);
        layout.Controls.Add(value, 0, 1);
        card.Controls.Add(layout);
        return card;
    }

    private static DateTime ClampDate(DateTime date) => date < new DateTime(1753, 1, 1) ? new DateTime(1753, 1, 1) : date;

    private void DateChanged(DateTimePicker changed)
    {
        if (_updating) return;
        _followToday = false;
        _updating = true;
        try
        {
            if (_from.Value.Date > _through.Value.Date)
            {
                if (changed == _from) _through.Value = _from.Value;
                else _from.Value = _through.Value;
            }
        }
        finally { _updating = false; }
        RefreshData();
    }

    private static Guid? SelectedId(ComboBox combo) => (combo.SelectedItem as Choice)?.Id;

    private static void SetChoices(ComboBox combo, IEnumerable<Choice> choices)
    {
        var old = SelectedId(combo);
        var items = choices.ToArray();
        // Keep selection and avoid resetting the dropdown during periodic refresh.
        if (combo.Items.Cast<Choice>().SequenceEqual(items)) return;
        combo.BeginUpdate();
        try
        {
            combo.Items.Clear();
            combo.Items.AddRange(items.Cast<object>().ToArray());
            combo.SelectedIndex = Math.Max(0, Array.FindIndex(items, item => item.Id == old));
        }
        finally { combo.EndUpdate(); }
    }

    private void UpdateFeederChoices()
    {
        var owner = _user.Role == UserRole.Administrator ? SelectedId(_owner) : null;
        var choices = _system.Feeders.GetVisibleFeeders(_user)
            .Where(f => !owner.HasValue || f.OwnerId == owner.Value)
            .Select(f => new Choice(f.Id, f.Name));
        SetChoices(_feeder, new[] { new Choice(null, "Все кормушки") }.Concat(choices));
    }

    public void RefreshData()
    {
        if (_updating || IsDisposed) return;
        _updating = true;
        try
        {
            if (_followToday)
            {
                var today = _system.State.SimulationTime.Date;
                _from.Value = ClampDate(today.AddDays(1 - _periodDays));
                _through.Value = ClampDate(today);
            }
            if (_user.Role == UserRole.Administrator)
            {
                var owners = _system.State.Users.Where(u => u.Role == UserRole.Owner)
                    .OrderBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .Select(u => new Choice(u.Id, u.DisplayName));
                SetChoices(_owner, new[] { new Choice(null, "Все владельцы") }.Concat(owners));
            }
            UpdateFeederChoices();
            var filter = new AnalyticsFilter(DateOnly.FromDateTime(_from.Value), DateOnly.FromDateTime(_through.Value),
                SelectedId(_feeder), _user.Role == UserRole.Administrator ? SelectedId(_owner) : null);
            var report = FeedingAnalytics.Build(_system, _user, filter);
            _total.Text = $"{report.TotalGrams:0.##} г";
            _stock.Text = $"{report.RemainingHopperGrams:0.##} г";
            _untilEmpty.Text = report.EarliestExhaustionDays is { } days ? $"{days:0.##} дн." : "Нет данных";
            _forecast.Text = report.Forecast is { } forecast ? $"{forecast.NextSevenDaysGrams:0.##} г" : "Нет данных";
            _statistics.Text = $"Выдач: {report.FeedingCount}   ·   Ручных: {report.ManualCount}   ·   Авто: {report.ScheduledCount}   ·   Средняя масса: {(report.TotalGrams > 0m ? $"{report.AverageGrams:0.##} г" : "—")}   ·   В мисках: {report.RemainingBowlGrams:0.##} г\n" +
                $"Успешных: {report.Outcomes.Completed}   ·   Частичных: {report.Outcomes.Partial}   ·   Неудачных: {report.Outcomes.Failed}   ·   Исход неизвестен: {report.Outcomes.Unknown}";
            _basis.Text = report.Forecast is { } f
                ? $"Основание: {f.BasisFrom:dd.MM}–{f.BasisThrough:dd.MM.yyyy}, {f.BasisGrams:0.##} г / {f.BasisDays} дн. = {f.DailyAverageGrams:0.##} г/день.\nДни без выдачи учитываются. Срок бака = остаток / средний суточный расход устройства."
                : "Для прогноза нужна хотя бы одна выдача с кормом за последние 7 дней выбранного периода.";
            _daily.SetData(filter, report.Days);
            _sources.SetData(report.ManualGrams, report.ScheduledGrams);
            UpdateComparison(report);
        }
        finally { _updating = false; }
    }
}
