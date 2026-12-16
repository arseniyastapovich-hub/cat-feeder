using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace CatFeeder.WinForms;

public static class LapkaTheme
{
    private static readonly Lazy<Icon> AppIcon = new(() =>
    {
        using var stream = typeof(LapkaTheme).Assembly.GetManifestResourceStream("CatFeeder.WinForms.Resources.Lapka.Brand.Lapka.ico")
            ?? throw new InvalidOperationException("Не найдена иконка приложения.");
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    });
    public static Icon ApplicationIcon => AppIcon.Value;
    public static readonly Color Background = Color.FromArgb(252, 249, 243);
    public static readonly Color Surface = Color.FromArgb(255, 253, 249);
    public static readonly Color Text = Color.FromArgb(50, 21, 37);
    public static readonly Color Muted = Color.FromArgb(107, 86, 93);
    public static readonly Color Accent = Color.FromArgb(250, 74, 18);
    public static readonly Color AccentDark = Color.FromArgb(169, 54, 15);
    public static readonly Color AccentLight = Color.FromArgb(255, 238, 224);
    public static readonly Color Peach = Color.FromArgb(248, 227, 205);
    public static readonly Color Warm = Color.FromArgb(249, 183, 142);
    public static readonly Color Honey = Color.FromArgb(230, 183, 90);
    public static readonly Color Warning = Color.FromArgb(159, 87, 30);
    public static readonly Color Error = Color.FromArgb(183, 67, 54);
    public static readonly Color Border = Color.FromArgb(227, 228, 218);
    public const int Gap = 8;
    public const int Radius = 12;
    private sealed class ButtonAppearance { public bool Primary, Hover, Down; }
    private static readonly ConditionalWeakTable<Button, ButtonAppearance> Buttons = new();

    public static Font Font(float size, bool semibold = false) =>
        new(semibold ? "Segoe UI Semibold" : "Segoe UI", size);

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void StyleButton(Button button, bool primary = false)
    {
        var appearance = Buttons.GetValue(button, b =>
        {
            var state = new ButtonAppearance();
            b.MouseEnter += (_, _) => { state.Hover = true; b.Invalidate(); };
            b.MouseLeave += (_, _) => { state.Hover = false; state.Down = false; b.Invalidate(); };
            b.MouseDown += (_, _) => { state.Down = true; b.Invalidate(); };
            b.MouseUp += (_, _) => { state.Down = false; b.Invalidate(); };
            b.GotFocus += (_, _) => b.Invalidate(); b.LostFocus += (_, _) => b.Invalidate();
            b.Paint += (_, e) =>
            {
                if (b.Width < 3 || b.Height < 3) return;
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(b.Parent?.BackColor ?? Background);
                Color fill = !b.Enabled ? Border : state.Primary ? (state.Down || state.Hover ? AccentDark : Accent)
                    : state.Down ? Border : state.Hover ? AccentLight : Surface;
                using var shape = Rounded(new RectangleF(1, 1, b.Width - 2, b.Height - 2), 8 * b.DeviceDpi / 96f);
                using var brush = new SolidBrush(fill); using var border = new Pen(state.Primary && b.Enabled ? fill : Border);
                g.FillPath(brush, shape); g.DrawPath(border, shape);
                TextRenderer.DrawText(g, b.Text, b.Font, b.ClientRectangle, !b.Enabled ? Muted : state.Primary ? Surface : Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                if (b.Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(b.ClientRectangle, -5, -5));
            };
            return state;
        });
        appearance.Primary = primary;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? AccentDark : AccentLight;
        button.FlatAppearance.MouseDownBackColor = primary ? AccentDark : Border;
        button.BackColor = primary ? Accent : Surface;
        button.ForeColor = primary ? Surface : Text;
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
        button.Padding = new Padding(12, 4, 12, 4);
        button.Invalidate();
    }

    public static void StyleTree(Control root)
    {
        foreach (Control child in root.Controls)
        {
            if (child is DataGridView grid)
            {
                grid.BackgroundColor = Surface;
                grid.BorderStyle = BorderStyle.None;
                grid.GridColor = Border;
                grid.EnableHeadersVisualStyles = false;
                grid.ColumnHeadersDefaultCellStyle.BackColor = AccentLight;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = AccentDark;
                grid.DefaultCellStyle.ForeColor = Text;
                grid.DefaultCellStyle.SelectionBackColor = AccentLight;
                grid.DefaultCellStyle.SelectionForeColor = AccentDark;
                grid.AlternatingRowsDefaultCellStyle.BackColor = Background;
            }
            if (child is Button button) StyleButton(button);
            StyleTree(child);
        }
    }
}

public static class LapkaMark
{
    public static void Draw(Graphics g, RectangleF bounds, bool light = false)
    {
        BrandArtwork.DrawMark(g, bounds);
    }
}
