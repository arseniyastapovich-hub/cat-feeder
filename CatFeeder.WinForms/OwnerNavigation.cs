namespace CatFeeder.WinForms;

public sealed class OwnerNavigation : Panel
{
    private readonly Dictionary<string, Button> _tabs = new();
    private readonly Button _notifications, _settings, _profile, _menu;
    private readonly Action<string> _navigate;
    private readonly ToolTip _tips = new();
    private string _selected = "Обзор";
    private int _unread;
    private static readonly Color Ink = Color.FromArgb(50, 21, 37);
    private static readonly Color Orange = Color.FromArgb(250, 74, 18);
    private static readonly Color Paper = Color.FromArgb(252, 249, 243);
    private int D(int n) => (int)Math.Round(n * DeviceDpi / 96f);

    public OwnerNavigation(IEnumerable<string> pages, string user, Action<string> navigate,
        Action notifications, Action settings, Action logout)
    {
        _navigate = navigate;
        BackColor = Paper;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        foreach (var page in pages.Where(p => p != "Настройки"))
        {
            string caption = page switch { "Обзор системы" => "Обзор", "Управление симуляцией" => "Симуляция", "Статистика" => "Аналитика", "Журнал" => "История", _ => page };
            var button = Make(caption, () => navigate(page));
            button.Tag = page;
            _tabs.Add(page, button);
        }
        _notifications = Make("", notifications);
        _notifications.AccessibleName = "Уведомления";
        _settings = Make("", settings);
        _settings.AccessibleName = "Настройки";
        _profile = Make(user.Length == 0 ? "?" : user.Substring(0, 1).ToUpperInvariant(), () => { });
        _profile.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(Color.FromArgb(255, 181, 145));
            int d = D(32);
            e.Graphics.FillEllipse(brush, (_profile.Width-d)/2, (_profile.Height-d)/2, d, d);
            TextRenderer.DrawText(e.Graphics, _profile.Text, _profile.Font, _profile.ClientRectangle, Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        _profile.AccessibleName = "Профиль";
        var profile = new ContextMenuStrip();
        profile.Items.Add(user).Enabled = false;
        profile.Items.Add("Выйти", null, (_, _) => logout());
        _profile.Click += (_, _) => profile.Show(_profile, new Point(0, _profile.Height));
        _menu = Make("Разделы ▾", () => { });
        var menu = new ContextMenuStrip();
        foreach (var pair in _tabs)
        {
            string key = pair.Key;
            menu.Items.Add(pair.Value.Text, null, (_, _) => _navigate(key));
        }
        _menu.Click += (_, _) => menu.Show(_menu, new Point(0, _menu.Height));
        _tips.SetToolTip(_notifications, "Уведомления");
        _tips.SetToolTip(_settings, "Настройки");
        _tips.SetToolTip(_profile, user);
        Disposed += (_, _) => { profile.Dispose(); menu.Dispose(); _tips.Dispose(); };
    }

    private Button Make(string text, Action action)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = Paper, ForeColor = Ink,
            Font = LapkaTheme.Font(13, true), Cursor = Cursors.Hand, TabStop = true };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => action();
        b.Paint += (_, e) =>
        {
            if (b == _notifications || b == _settings)
                WorkspaceIcon.Draw(e.Graphics, b == _notifications ? "Уведомления" : "Настройки",
                    new RectangleF((b.Width-D(23))/2, (b.Height-D(23))/2, D(23), D(23)), Ink);
            if (b.Tag as string == _selected)
            {
                using var pen = new Pen(Orange, D(4)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
                e.Graphics.DrawLine(pen, D(12), b.Height - D(5), b.Width - D(12), b.Height - D(5));
            }
        };
        Controls.Add(b);
        return b;
    }

    public void SelectPage(string page)
    {
        _selected = page;
        foreach (var pair in _tabs) { pair.Value.Font = LapkaTheme.Font(12, pair.Key == page); pair.Value.Invalidate(); }
    }
    public void SetUnread(int count) { if (_unread != count) { _unread = count; Invalidate(); } }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_profile is null || _settings is null || _notifications is null || _menu is null) return;
        int right = ClientSize.Width - D(14);
        foreach (var b in new[] { _profile, _settings, _notifications })
        { right -= D(42); b.SetBounds(right, D(5), D(40), D(46)); right -= D(4); }
        int x = D(124);
        int available = Math.Max(0, right - x - D(12));
        int natural = _tabs.Values.Sum(b => D(32) + TextRenderer.MeasureText(b.Text, b.Font).Width);
        bool compact = available < natural;
        _menu.Visible = compact;
        _menu.SetBounds(x, D(4), D(110), D(47));

        int extra = _tabs.Count == 0 ? 0 : Math.Max(0, available - natural) / _tabs.Count;
        foreach (var b in _tabs.Values)
        {
            b.Visible = !compact;
            int width = D(24) + TextRenderer.MeasureText(b.Text, b.Font).Width + extra;
            b.SetBounds(x, D(4), width, D(47)); x += width + D(8);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        LapkaMark.Draw(e.Graphics, new RectangleF(D(8), D(10), D(36), D(36)));
        using var font = LapkaTheme.Font(17, true);
        TextRenderer.DrawText(e.Graphics, "Лапка", font, new Rectangle(D(46), 0, D(75), Height), Ink,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        using var line = new Pen(Color.FromArgb(218, 205, 194));
        e.Graphics.DrawLine(line, 0, Height - 1, Width, Height - 1);
        if (_unread > 0 && _notifications is not null)
        {
            using var brush = new SolidBrush(Orange);
            e.Graphics.FillEllipse(brush, _notifications.Right - D(10), D(11), D(8), D(8));
        }
    }
}
