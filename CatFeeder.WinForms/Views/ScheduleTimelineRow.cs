using System.Drawing.Drawing2D;
using CatFeeder.Core.Models;

namespace CatFeeder.WinForms.Views;

internal sealed class ScheduleTimelineRow : Control
{
    private readonly ScheduledFeeding _feeding;
    internal ScheduleTimelineRow(ScheduledFeeding feeding)
    {
        _feeding = feeding;
        Height = 50; Margin = Padding.Empty; BackColor = LapkaTheme.Background;
        AccessibleName = $"{feeding.Time:HH:mm}, {feeding.TargetGrams:0.###} г, {feeding.Portions} порций";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int d(int n) => WorkspaceStyle.Scale(this, n);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = d(15), y = Height / 2;
        using var line = new Pen(LapkaTheme.Border, d(2));
        g.DrawLine(line, x, 0, x, Height);
        using var dot = new SolidBrush(LapkaTheme.Accent);
        g.FillEllipse(dot, x - d(5), y - d(5), d(10), d(10));
        using var time = LapkaTheme.Font(13, true);
        using var info = LapkaTheme.Font(11);
        TextRenderer.DrawText(g, _feeding.Time.ToString("HH:mm"), time, new Rectangle(d(32), 0, d(72), Height),
            LapkaTheme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, $"{_feeding.TargetGrams:0.###} г · {_feeding.Portions} порц.", info,
            new Rectangle(d(106), 0, Math.Max(0, Width - d(110)), Height), LapkaTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
