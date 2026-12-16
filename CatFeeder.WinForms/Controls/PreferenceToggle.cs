namespace CatFeeder.WinForms.Controls;

public sealed class PreferenceToggle : CheckBox
{
    public PreferenceToggle()
    {
        AutoSize = false;
        Height = 38;
        Cursor = Cursors.Hand;
        ForeColor = LapkaTheme.Text;
        Font = LapkaTheme.Font(10);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        CheckedChanged += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        float s = DeviceDpi / 96f;
        var rect = new RectangleF(2 * s, (Height - 22 * s) / 2, 40 * s, 22 * s);
        using var shape = LapkaTheme.Rounded(rect, 11 * s);
        using var track = new SolidBrush(Checked ? LapkaTheme.Accent : LapkaTheme.Border);
        g.FillPath(track, shape);
        using var thumb = new SolidBrush(LapkaTheme.Surface);
        g.FillEllipse(thumb, Checked ? rect.Right - 19 * s : rect.Left + 3 * s,
            rect.Top + 3 * s, 16 * s, 16 * s);
        var textRect = new Rectangle((int)(52 * s), 0, Math.Max(0, Width - (int)(52 * s)), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? ForeColor : LapkaTheme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}
