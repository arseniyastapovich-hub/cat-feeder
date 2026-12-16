using System.Drawing.Drawing2D;

namespace CatFeeder.WinForms;

public class RoundedPanel : Panel
{
    public RoundedPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = LapkaTheme.Surface;
        Padding = new Padding(16);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? LapkaTheme.Background);
        if (Width < 2 || Height < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = LapkaTheme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), LapkaTheme.Radius);
        using var fill = new SolidBrush(BackColor);
        using var line = new Pen(LapkaTheme.Border);
        e.Graphics.FillPath(fill, shape);
        e.Graphics.DrawPath(line, shape);
    }
}

public static class WorkspaceIcon
{
    public static void Draw(Graphics g, string name, RectangleF r, Color color)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 24, r.Height / 24);
        using var p = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        void Line(params PointF[] points) => g.DrawLines(p, points);
        switch (name)
        {
            case "Обзор": case "Обзор системы":
                foreach (var x in new[] { 4, 14 })
                    foreach (var y in new[] { 4, 14 }) g.DrawRectangle(p, x, y, 6, 6);
                break;
            case "Кормушки":
                g.DrawRectangle(p, 7, 3, 10, 10);
                Line(new(7, 13), new(4, 17), new(5, 20), new(19, 20), new(20, 17), new(17, 13));
                break;
            case "Расписания":
                g.DrawEllipse(p, 3, 3, 18, 18); Line(new(12, 6), new(12, 12), new(16, 15)); break;
            case "Статистика":
                Line(new(4, 20), new(20, 20)); g.DrawRectangle(p, 6, 12, 3, 6);
                g.DrawRectangle(p, 11, 8, 3, 10); g.DrawRectangle(p, 16, 4, 3, 14); break;
            case "Журнал":
                g.DrawRectangle(p, 5, 3, 14, 18);
                for (int y = 8; y <= 16; y += 4) Line(new(8, y), new(16, y)); break;
            case "Пользователи":
                g.DrawEllipse(p, 8, 3, 8, 8);
                g.DrawArc(p, 4, 12, 16, 15, 180, 180); break;
            case "Настройки": case "Управление симуляцией":
                foreach (int y in new[] { 6, 12, 18 })
                { Line(new(3, y), new(21, y)); g.DrawEllipse(p, y == 12 ? 13 : 7, y - 2, 4, 4); }
                break;
            case "Уведомления":
                g.DrawArc(p, 6, 4, 12, 14, 180, 180);
                Line(new(6, 11), new(5, 17), new(19, 17), new(18, 11));
                g.DrawArc(p, 10, 17, 4, 4, 0, 180); break;
            default:
                Line(new(11, 5), new(5, 5), new(5, 19), new(11, 19));
                Line(new(10, 12), new(21, 12), new(17, 8)); Line(new(21, 12), new(17, 16)); break;
        }
        g.Restore(saved);
    }
}

public sealed class NavigationButton : Button
{
    public bool Active { get; set; }
    public bool Compact { get; set; }
    public NavigationButton(string text)
    {
        Text = text;
        Height = 44;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        TabStop = true;
        TextAlign = ContentAlignment.MiddleLeft;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? LapkaTheme.Surface);
        var bounds = new RectangleF(1, 2, Width - 2, Height - 4);
        using var path = LapkaTheme.Rounded(bounds, 9);
        using var brush = new SolidBrush(Active ? LapkaTheme.AccentLight :
            ClientRectangle.Contains(PointToClient(MousePosition)) ? LapkaTheme.Background : LapkaTheme.Surface);
        g.FillPath(brush, path);
        var color = Active ? LapkaTheme.AccentDark : LapkaTheme.Muted;
        float s = DeviceDpi / 96f;
        WorkspaceIcon.Draw(g, Text, new RectangleF(Compact ? (Width - 22 * s) / 2 : 12 * s, (Height - 22 * s) / 2, 22 * s, 22 * s), color);
        string caption = Text switch { "Статистика" => "Аналитика", "Журнал" => "История", "Управление симуляцией" => "Симуляция", _ => Text };
        if (!Compact) TextRenderer.DrawText(g, caption, Font, new Rectangle((int)(44 * s), 0, Width - (int)(48 * s), Height),
            Active ? LapkaTheme.AccentDark : LapkaTheme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        if (Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4));
    }
}

public sealed class WorkspaceSidebar : Panel
{
    private readonly Dictionary<string, NavigationButton> _buttons = new();
    private readonly ToolTip _tips = new();
    private readonly Panel _brand, _footer;
    private readonly NavigationButton _exit;
    private bool _compact;
    public WorkspaceSidebar(IEnumerable<string> pages, string user, string role, Action<string> navigate, Action logout)
    {
        BackColor = LapkaTheme.Surface;
        Width = 224;
        Padding = new Padding(12);
        var brand = _brand = new Panel { Dock = DockStyle.Top, Height = 82 };
        brand.Paint += (_, e) => { float s = DeviceDpi / 96f; LapkaMark.Draw(e.Graphics, new RectangleF(_compact ? (brand.Width - 48 * s) / 2 : 4 * s, 12 * s, 48 * s, 48 * s)); };
        brand.Controls.Add(new Label { Text = "Лапка", Font = LapkaTheme.Font(20, true), ForeColor = LapkaTheme.Text,
            Location = new Point(56, 13), AutoSize = true });
        brand.Controls.Add(new Label { Text = "Умные кормушки", Font = LapkaTheme.Font(9), ForeColor = LapkaTheme.Muted,
            Location = new Point(57, 48), AutoSize = true });
        var footer = _footer = new Panel { Dock = DockStyle.Bottom, Height = 112 };
        footer.Controls.Add(new Label { Text = user, Font = LapkaTheme.Font(11, true), ForeColor = LapkaTheme.Text,
            Dock = DockStyle.Top, Height = 24, AutoEllipsis = true });
        var roleLabel = new Label { Text = role, ForeColor = LapkaTheme.Muted, Dock = DockStyle.Top, Height = 24 };
        footer.Controls.Add(roleLabel);
        roleLabel.BringToFront();
        var exit = _exit = new NavigationButton("Выход") { Dock = DockStyle.Bottom, Height = 40 };
        exit.Click += (_, _) => logout();
        footer.Controls.Add(exit);
        var list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(0, 8, 0, 0) };
        foreach (var page in pages)
        {
            var button = new NavigationButton(page) { Width = 192, Margin = new Padding(0, 0, 0, 4), Font = LapkaTheme.Font(10, true) };
            button.Click += (_, _) => navigate(page);
            _buttons.Add(page, button);
            list.Controls.Add(button);
        }
        Controls.Add(list);
        Controls.Add(footer);
        Controls.Add(brand);
    }

    public void SetCompact(bool compact)
    {
        if (_compact == compact) return;
        _compact = compact;
        foreach (Control label in _brand.Controls) label.Visible = !compact;
        foreach (Control label in _footer.Controls) if (label != _exit) label.Visible = !compact;
        foreach (var button in _buttons.Values.Append(_exit))
        {
            button.Compact = compact;
            if (button != _exit) button.Width = LogicalToDeviceUnits(compact ? 48 : 192);
            _tips.SetToolTip(button, compact ? button.Text : string.Empty);
            button.AccessibleName = button.Text;
            button.Invalidate();
        }
        _brand.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tips.Dispose();
        base.Dispose(disposing);
    }

    public void SelectPage(string page)
    {
        foreach (var pair in _buttons) { pair.Value.Active = pair.Key == page; pair.Value.Invalidate(); }
    }
}

// Заголовки страниц заменены боковой навигацией.
public sealed class WorkspacePages : TabControl
{
    public WorkspacePages() { SizeMode = TabSizeMode.Fixed; ItemSize = new Size(1, 1); }
    public override Rectangle DisplayRectangle => ClientRectangle;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x1328) { m.Result = IntPtr.Zero; return; } // TCM_ADJUSTRECT
        base.WndProc(ref m);
    }
}
