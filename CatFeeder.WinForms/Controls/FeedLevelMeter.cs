namespace CatFeeder.WinForms.Controls;

public sealed class FeedLevelMeter : Control
{
    private decimal _capacity, _existing, _added;
    public FeedLevelMeter()
    {
        Height = 22;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.ProgressBar;
    }

    public void SetLevel(decimal capacity, decimal existing, decimal added)
    {
        _capacity = Math.Max(0, capacity);
        _existing = Math.Clamp(existing, 0, _capacity);
        _added = Math.Clamp(added, 0, _capacity - _existing);
        AccessibleName = $"В баке {_existing:0.###} г, добавится {_added:0.###} г из {_capacity:0.###} г";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rect = new RectangleF(1, 2, Math.Max(1, Width - 2), Math.Max(1, Height - 4));
        using var shape = LapkaTheme.Rounded(rect, rect.Height / 2);
        using var empty = new SolidBrush(LapkaTheme.Border);
        g.FillPath(empty, shape);
        if (_capacity == 0) return;
        var state = g.Save();
        g.SetClip(shape);
        using var existing = new SolidBrush(LapkaTheme.Accent);
        using var added = new SolidBrush(LapkaTheme.Honey);
        float currentWidth = (float)(_existing / _capacity) * rect.Width;
        float addedWidth = (float)(_added / _capacity) * rect.Width;
        g.FillRectangle(existing, rect.X, rect.Y, currentWidth, rect.Height);
        g.FillRectangle(added, rect.X + currentWidth, rect.Y, addedWidth, rect.Height);
        g.Restore(state);
    }
}
