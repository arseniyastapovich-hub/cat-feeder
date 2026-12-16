using System.Drawing;
using System.Drawing.Drawing2D;
using CatFeeder.Core.Analytics;

namespace CatFeeder.WinForms.Analytics;

internal sealed class DailyChart : Control
{
    private readonly ToolTip _tip = new();
    private string? _tipText;
    private int D(int n) => (int)Math.Round(n * DeviceDpi / 96f);
    private AnalyticsFilter? _filter;
    private IReadOnlyList<DailyDispensing> _days = Array.Empty<DailyDispensing>();

    public DailyChart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = AnalyticsColors.White;
        AccessibleName = "Выдача корма по дням";
    }

    public void SetData(AnalyticsFilter filter, IReadOnlyList<DailyDispensing> days)
    {
        _filter = filter;
        _days = days;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var title = new Font(Font, FontStyle.Bold);
        TextRenderer.DrawText(g, "Выдача по дням, г", title, new Point(D(14), D(14)), AnalyticsColors.Text);
        if (_filter is null) return;
        var plot = new Rectangle(D(64), D(52), ClientSize.Width - D(82), ClientSize.Height - D(92));
        if (plot.Width < 30 || plot.Height < 30)
        {
            TextRenderer.DrawText(g, $"{_days.Sum(d => d.Grams):0.##} г за период", Font,
                new Point(D(14), D(38)), AnalyticsColors.Muted);
            return;
        }

        int start = _filter.From.DayNumber;
        int span = _filter.Through.DayNumber - start + 1;
        // Aggregate adjacent days when a bar per day would be unreadable.
        int maxBars = Math.Max(1, plot.Width / D(15));
        int bucketSize = Math.Max(1, (int)Math.Ceiling((double)span / maxBars));
        int buckets = (span - 1) / bucketSize + 1;
        var values = new decimal[buckets];
        foreach (var day in _days)
        {
            int index = (day.Date.DayNumber - start) / bucketSize;
            if (index >= 0 && index < buckets) values[index] += day.Grams;
        }
        decimal maximum = values.Length == 0 ? 0m : values.Max();
        if (maximum <= 0m) maximum = 1m;
        using var grid = new Pen(Color.FromArgb(224, 229, 235));
        for (int i = 0; i <= 4; i++)
        {
            int y = plot.Bottom - plot.Height * i / 4;
            g.DrawLine(grid, plot.Left, y, plot.Right, y);
            string label = $"{maximum * i / 4:0.##}";
            TextRenderer.DrawText(g, label, Font, new Rectangle(D(2), y - D(12), D(56), D(24)), AnalyticsColors.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        using var bar = new SolidBrush(AnalyticsColors.Green);
        float slot = (float)plot.Width / buckets;
        for (int i = 0; i < buckets; i++)
        {
            if (values[i] <= 0m) continue;
            float height = (float)(values[i] / maximum) * plot.Height;
            float width = Math.Max(2, slot * .65f);
            float x = plot.Left + slot * i + (slot - width) / 2;
            g.FillRectangle(bar, x, plot.Bottom - height, width, height);
        }
        int labelCount = Math.Min(4, buckets);
        for (int i = 0; i < labelCount; i++)
        {
            int index = labelCount == 1 ? 0 : (int)Math.Round((double)i * (buckets - 1) / (labelCount - 1));
            int dayNumber = Math.Min(_filter.Through.DayNumber, start + index * bucketSize);
            string label = DateOnly.FromDayNumber(dayNumber).ToString("dd.MM.yy");
            int x = plot.Left + (int)(slot * (index + .5f));
            var rect = new Rectangle(Math.Clamp(x - D(34), 0, Math.Max(0, ClientSize.Width - D(68))), plot.Bottom + D(5), D(68), D(24));
            TextRenderer.DrawText(g, label, Font, rect, AnalyticsColors.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        if (_days.Count == 0)
            TextRenderer.DrawText(g, "Нет выдач за период", Font, plot, AnalyticsColors.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        else if (bucketSize > 1)
            TextRenderer.DrawText(g, $"Интервал столбца: {bucketSize} дн.", Font, new Point(D(14), D(32)), AnalyticsColors.Muted);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_filter is null) return;
        int width = ClientSize.Width - D(82), span = _filter.Through.DayNumber - _filter.From.DayNumber + 1;
        if (width <= 0 || span <= 0 || e.X < D(64) || e.X >= D(64) + width) return;
        int step = Math.Max(1, (int)Math.Ceiling((double)span / Math.Max(1, width / D(15))));
        int buckets = (span - 1) / step + 1;
        int index = Math.Min(buckets - 1, (e.X - D(64)) * buckets / width);
        var first = _filter.From.AddDays(index * step);
        var last = _filter.From.AddDays(Math.Min(span - 1, (index + 1) * step - 1));
        decimal grams = _days.Where(d => d.Date >= first && d.Date <= last).Sum(d => d.Grams);
        string text = $"{first:dd.MM.yyyy}" + (first == last ? "" : $" – {last:dd.MM.yyyy}") + $" · {grams:0.##} г";
        if (_tipText != text) { _tipText = text; _tip.SetToolTip(this, text); }
    }
    protected override void Dispose(bool disposing) { if (disposing) _tip.Dispose(); base.Dispose(disposing); }
}

internal sealed class SourceChart : Control
{
    private readonly ToolTip _tip = new();
    private int D(int n) => (int)Math.Round(n * DeviceDpi / 96f);
    private decimal _manual;
    private decimal _scheduled;

    public SourceChart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = AnalyticsColors.White;
        AccessibleName = "Распределение выдачи по источникам";
    }

    public void SetData(decimal manual, decimal scheduled)
    {
        _manual = manual;
        _scheduled = scheduled;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var title = new Font(Font, FontStyle.Bold);
        TextRenderer.DrawText(g, "Источники выдачи", title, new Point(D(14), D(14)), AnalyticsColors.Text);
        int diameter = Math.Min(ClientSize.Width - D(36), ClientSize.Height - D(126));
        if (diameter < 20)
        {
            DrawLegend(g, D(39), AnalyticsColors.Green, $"Вручную · {_manual:0.##} г");
            DrawLegend(g, D(62), AnalyticsColors.Orange, $"По расписанию · {_scheduled:0.##} г");
            return;
        }
        var ring = new Rectangle((ClientSize.Width - diameter) / 2, D(42), diameter, diameter);
        float thickness = Math.Max(5, diameter * .15f);
        using var empty = new Pen(AnalyticsColors.Pale, thickness);
        using var manual = new Pen(AnalyticsColors.Green, thickness);
        using var scheduled = new Pen(AnalyticsColors.Orange, thickness);
        float inset = thickness / 2;
        var bounds = new RectangleF(ring.X + inset, ring.Y + inset, ring.Width - thickness, ring.Height - thickness);
        decimal total = _manual + _scheduled;
        if (total <= 0m) g.DrawEllipse(empty, bounds);
        else
        {
            float angle = (float)(_manual / total * 360m);
            if (angle > 0) g.DrawArc(manual, bounds, -90, angle);
            if (angle < 360) g.DrawArc(scheduled, bounds, -90 + angle, 360 - angle);
        }
        int legendY = ring.Bottom + D(9);
        DrawLegend(g, legendY, AnalyticsColors.Green, $"Вручную · {_manual:0.##} г");
        DrawLegend(g, legendY + D(23), AnalyticsColors.Orange, $"По расписанию · {_scheduled:0.##} г");
    }

    private void DrawLegend(Graphics g, int y, Color color, string text)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, D(15), y + D(5), D(10), D(10));
        TextRenderer.DrawText(g, text, Font, new Rectangle(D(31), y, Math.Max(0, ClientSize.Width - D(36)), D(24)),
            AnalyticsColors.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        decimal total = _manual + _scheduled;
        _tip.SetToolTip(this, total > 0 ? $"Вручную {_manual / total:P0} · По расписанию {_scheduled / total:P0}" : "Нет выдач за период");
    }
    protected override void Dispose(bool disposing) { if (disposing) _tip.Dispose(); base.Dispose(disposing); }
}
