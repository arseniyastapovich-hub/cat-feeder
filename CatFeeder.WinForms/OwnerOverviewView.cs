using System.Drawing.Drawing2D;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.WinForms.Visualization;

namespace CatFeeder.WinForms;

/// <summary>Owner dashboard. The room scene is a single persistent control whose state follows the selected feeder.</summary>
public sealed class OwnerOverviewView : UserControl
{
    private static readonly Color Ink = Color.FromArgb(50, 21, 37);
    private static readonly Color Paper = Color.FromArgb(252, 249, 243);
    private static readonly Color Orange = Color.FromArgb(250, 74, 18);
    private static readonly Color LinkInk = Color.FromArgb(169, 54, 15);
    private static readonly Color Olive = Color.FromArgb(85, 112, 54);
    private static readonly Color Line = Color.FromArgb(221, 210, 198);

    private readonly CatFeederSystem _system;
    private readonly User _user;
    private bool IsAdmin => _user.Role == UserRole.Administrator;
    private readonly Action<Feeder, string> _action;
    private readonly Action<string> _navigate;
    private readonly Canvas _canvas;
    private readonly LapkaScene _scene = new() { Visible = false, TabStop = false };
    private readonly OwnerFeederPicker _selector = new();
    private readonly OwnerActionButton _feed = new(true) { Text = "Покормить" };
    private readonly OwnerActionButton _refill = new(false) { Text = "+  Пополнить" };
    private readonly OwnerActionButton _assign = new(false) { Text = "Назначить расписание" };
    private readonly LinkLabel _schedule = Link("Расписание ↗");
    private readonly LinkLabel _devices = Link("Кормушки ↗");
    private readonly ToolTip _tip = new();
    private readonly ContextMenuStrip _feederMenu = new();
    private List<Feeder> _feeders = new();
    private Feeder? Selected => _selector.SelectedItem is FeederChoice choice
        ? _feeders.FirstOrDefault(feeder => feeder.Id == choice.Id) : null;
    private bool _updating;
    private bool _disposed;

    private static LinkLabel Link(string text) => new()
    {
        Text = text, AutoSize = true, LinkColor = LinkInk, ActiveLinkColor = Ink,
        VisitedLinkColor = LinkInk, BackColor = Paper, Font = LapkaTheme.Font(11, true),
        Cursor = Cursors.Hand
    };

    private int D(float n) => (int)Math.Round(n * DeviceDpi / 96f);
    private sealed record FeederChoice(Guid Id, string Name);

    public OwnerOverviewView(CatFeederSystem system, User user,
        Action<Feeder, string> action, Action<string> navigate)
    {
        _system = system;
        _user = user;
        _action = action;
        _navigate = navigate;
        BackColor = Paper;
        AutoScroll = true;
        DoubleBuffered = true;

        _canvas = new Canvas(this) { BackColor = Paper, Dock = DockStyle.Top, Margin = Padding.Empty };
        Controls.Add(_canvas);
        _canvas.Controls.Add(_scene);
        _canvas.Controls.AddRange(new Control[] { _selector, _feed, _refill, _assign, _schedule, _devices });
        _scene.SendToBack();
        _scene.Paint += (_, e) => _canvas.DrawSceneOverlay(e.Graphics, _scene.Location);
        _selector.Font = LapkaTheme.Font(13, true);
        _selector.SelectedIndexChanged += (_, _) =>
        {
            if (_updating) return;
            UpdateControls(resetScene: true);
            _canvas.Invalidate();
        };
        _selector.Click += (_, _) => ShowFeederMenu();
        _selector.KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Enter or Keys.Space or Keys.Down)
            { ShowFeederMenu(); e.Handled = true; }
        };
        if (IsAdmin)
        {
            _feed.Text = "Мониторинг";
            _refill.Text = "Симуляция";
            _feed.Click += (_, _) => _navigate("Кормушки");
            _refill.Click += (_, _) => _navigate("Управление симуляцией");
        }
        else
        {
            _feed.Click += (_, _) => Act("Покормить");
            _refill.Click += (_, _) => Act("Пополнить");
        }
        _assign.Click += (_, _) =>
        {
            if (Selected is null) _navigate("Кормушки");
            else Act("Назначить");
        };
        _schedule.LinkClicked += (_, _) => _navigate("Расписания");
        _devices.LinkClicked += (_, _) => _navigate("Кормушки");
        _tip.SetToolTip(_selector, "Выберите кормушку. Нажмите Enter, чтобы открыть список.");
        _feederMenu.Closed += (_, _) => _selector.Focus();
        VisibleChanged += (_, _) => { if (Visible) Tick(); };
        Disposed += (_, _) =>
        {
            _disposed = true;
            _tip.Dispose();
            _feederMenu.Dispose();
        };
        RefreshData();
    }

    private void ShowFeederMenu()
    {
        if (_feederMenu.Visible) return;
        _feederMenu.Items.Clear();
        foreach (var feeder in _feeders)
        {
            var item = new ToolStripMenuItem(feeder.Name) { Tag = feeder.Id, Checked = feeder.Id == Selected?.Id };
            item.Click += (_, _) =>
            {
                var index = _selector.Items.Cast<FeederChoice>().ToList().FindIndex(choice => choice.Id == feeder.Id);
                if (index >= 0) _selector.SelectedIndex = index;
            };
            _feederMenu.Items.Add(item);
        }
        if (_feederMenu.Items.Count == 0)
            _feederMenu.Items.Add(new ToolStripMenuItem("Кормушек пока нет") { Enabled = false });
        _feederMenu.Show(_selector, new Point(0, _selector.Height));
    }

    private void Act(string action)
    {
        if (!IsAdmin && Selected is { } feeder) _action(feeder, action);
    }

    public void RefreshData()
    {
        if (_disposed) return;
        var old = Selected?.Id;
        _feeders = _system.Feeders.GetVisibleFeeders(_user).ToList();
        var choices = _feeders.Select(feeder => new FeederChoice(feeder.Id, feeder.Name)).ToArray();
        if (!_selector.Items.Cast<FeederChoice>().SequenceEqual(choices))
        {
            _updating = true;
            _selector.ClearItems();
            _selector.AddItems(choices);
            _selector.SelectedIndex = choices.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(choices, item => item.Id == old));
            _updating = false;
        }
        UpdateControls(resetScene: old != Selected?.Id);
        _canvas.Invalidate();
    }

    /// <summary>Fast visual tick. It never creates or replaces the scene component.</summary>
    public void Tick()
    {
        if (_disposed || !Visible) return;
        var feeder = Selected;
        _scene.SetState(feeder, _system.State.SimulationPaused,
            InterfaceSettings.Current.AnimationsEnabled && !InterfaceSettings.Current.ReduceMotion);
        _scene.Invalidate();
        _canvas.Invalidate();
    }

    private void UpdateControls(bool resetScene)
    {
        var feeder = Selected;
        bool scheduled = feeder is not null && _system.Schedules.GetAssignment(feeder.Id) is not null;
        _feed.Visible = feeder is not null;
        _refill.Visible = feeder is not null;
        _feed.Enabled = IsAdmin || feeder is not null && !feeder.IsHopperEmpty() && !_system.State.SimulationPaused;
        _refill.Enabled = feeder is not null;
        _assign.Visible = feeder is null || (!IsAdmin && !scheduled);
        _assign.Text = feeder is null ? "Добавить кормушку" : "Назначить расписание";
        _selector.Text = feeder?.Name ?? "Выберите кормушку";
        _selector.Enabled = _feeders.Count > 0;
        if (resetScene) _scene.Reset();
        _scene.Visible = feeder is not null;
        if (_canvas.Width > 0) _canvas.Arrange();
        _scene.SetState(feeder, _system.State.SimulationPaused,
            InterfaceSettings.Current.AnimationsEnabled && !InterfaceSettings.Current.ReduceMotion);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_canvas is null) return;
        int width = Math.Max(1, ClientSize.Width - (VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0));
        _canvas.Width = width;
        _canvas.Arrange();
    }

    private sealed class OwnerFeederPicker : Button
    {
        private readonly List<object> _items = new();
        private int _selectedIndex = -1;
        public IEnumerable<object> Items => _items;
        public object? SelectedItem => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null;
        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                int next = value < 0 || value >= _items.Count ? -1 : value;
                if (_selectedIndex == next) return;
                _selectedIndex = next;
                Text = SelectedItem?.ToString() ?? "Выберите кормушку";
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler? SelectedIndexChanged;
        public void ClearItems() => _items.Clear();
        public void AddItems(IEnumerable<object> items) => _items.AddRange(items);
        public OwnerFeederPicker()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.FromArgb(255, 247, 235);
            ForeColor = Ink;
            Cursor = Cursors.Hand;
            AccessibleName = "Выбор кормушки";
            TextAlign = ContentAlignment.MiddleLeft;
            Padding = new Padding(12, 0, 27, 0);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = LapkaTheme.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 9 * DeviceDpi / 96f);
            using var fill = new SolidBrush(BackColor);
            using var border = new Pen(Color.FromArgb(130, 77, 56, 49), DeviceDpi / 96f);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(12, 0, Math.Max(0, Width - 39), Height), ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            using var pen = new Pen(Ink, 2 * DeviceDpi / 96f);
            float cx = Width - 17 * DeviceDpi / 96f, cy = Height / 2f;
            e.Graphics.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
            if (Focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4));
        }
    }

    private sealed class Canvas : Panel
    {
        private readonly OwnerOverviewView _owner;
        private RectangleF _hero, _sceneLogical, _lower;
        private float _w, _scale;
        private bool _narrow;
        private int D(float n) => _owner.D(n);
        private void Place(Control control, float x, float y, float width, float height)
        {
            int w = Math.Max(1, D(width)), h = Math.Max(1, D(height));
            if (control is OwnerActionButton or OwnerFeederPicker)
            {
                bool inside = !_narrow && _owner._feeders.Count > 0;
                Control parent = inside ? _owner._scene : this;
                if (control.Parent != parent) parent.Controls.Add(control);
                if (inside) { x -= _hero.X; y -= _hero.Y; }
            }
            control.SetBounds(D(x), D(y), w, h);
            if (control is OwnerActionButton or OwnerFeederPicker)
            {
                var previous = control.Region;
                control.Region = new Region(LapkaTheme.Rounded(new RectangleF(0, 0, w, h), D(9)));
                previous?.Dispose();
            }
        }

        public Canvas(OwnerOverviewView owner) { _owner = owner; DoubleBuffered = true; }

        public void Arrange()
        {
            if (Width <= 0) return;
            _scale = _owner.DeviceDpi / 96f;
            _w = Width / _scale;
            float viewportHeight = Math.Max(500, _owner.ClientSize.Height / _scale);
            _narrow = _w < 850;
            float margin = _w < 480 ? 14 : 24;
            float heroHeight = _narrow ? Math.Clamp(_w * .78f, 440, 540) : Math.Clamp(viewportHeight * .49f, 270, 405);
            _hero = new RectangleF(margin, 8, Math.Max(200, _w - margin * 2), heroHeight);
            _lower = new RectangleF(margin, _hero.Bottom + 18, _w - margin * 2,
                Math.Max(220, viewportHeight - _hero.Bottom - 38));

            _owner._scene.HasOverlay = !_narrow;
            float sceneLeft = _hero.X;
            float sceneTop = _narrow ? _hero.Y + 248 : _hero.Y;
            float sceneWidth = _hero.Width;
            float sceneHeight = _narrow ? _hero.Bottom - sceneTop : _hero.Height;
            _sceneLogical = new RectangleF(sceneLeft, sceneTop, sceneWidth, sceneHeight);
            Place(_owner._scene, sceneLeft, sceneTop, sceneWidth, sceneHeight);
            var oldRegion = _owner._scene.Region;
            _owner._scene.Region = new Region(LapkaTheme.Rounded(new RectangleF(0, 0,
                D(sceneWidth), D(sceneHeight)), D(20)));
            oldRegion?.Dispose();
            Place(_owner._selector, _hero.X + 20, _hero.Y + 16, Math.Min(245, _hero.Width * .43f), 38);
            Place(_owner._feed, _hero.X + 20, _hero.Y + (_narrow ? 192 : _hero.Height - 72), 160, 44);
            Place(_owner._refill, _hero.X + 190, _hero.Y + (_narrow ? 192 : _hero.Height - 72), 154, 44);
            Place(_owner._assign, _hero.X + 20, _hero.Y + (_narrow ? 146 : _hero.Height - 116), 190, 36);
            _owner._schedule.Visible = _owner._feeders.Count > 0;
            Place(_owner._schedule, _lower.X + _lower.Width * .5f - 115, _lower.Y + 4, 115, 28);
            Place(_owner._devices, _lower.Right - 116, _lower.Y + 4, 116, 28);
            int bottom = D(Math.Max(viewportHeight - 12, _hero.Bottom + _lower.Height + 8));
            Height = Math.Max(1, bottom);
            Invalidate();
        }

        public void DrawSceneOverlay(Graphics graphics, Point sceneLocation)
        {
            if (_narrow || !_owner._scene.Visible) return;
            var state = graphics.Save();
            try
            {
                using var transform = new Matrix(_scale, 0, 0, _scale, -sceneLocation.X, -sceneLocation.Y);
                graphics.Transform = transform;
                DrawHero(graphics);
            }
            finally { graphics.Restore(state); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_w <= 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var saved = g.Save();
            g.ScaleTransform(_scale, _scale);
            try
            {
                using var shape = LapkaTheme.Rounded(_hero, 20);
                var clip = g.Save();
                g.SetClip(shape);
                using (var bg = new LinearGradientBrush(_hero, Color.FromArgb(255, 222, 157), Color.FromArgb(231, 153, 82), 0f))
                    g.FillRectangle(bg, _hero);
                if (!_owner._scene.Visible)
                {
                    using var wash = new SolidBrush(Color.FromArgb(105, 255, 247, 225));
                    g.FillRectangle(wash, _hero);
                }
                if (_narrow)
                {
                    using var cover = new SolidBrush(Color.FromArgb(245, 194, 120));
                    g.FillRectangle(cover, _hero.X, _hero.Y, _hero.Width, 248);
                }
                if (!_owner._scene.Visible || _narrow) DrawHero(g);
                if (!_owner._scene.Visible && _owner._feeders.Count == 0)
                    BrandArtwork.DrawEmpty(g, new RectangleF(_hero.X + _hero.Width * .53f, _hero.Y + 54,
                        _hero.Width * .36f, _hero.Height - 70));
                g.Restore(clip);
                DrawLower(g);
            }
            finally { g.Restore(saved); }
        }

        private void DrawHero(Graphics g)
        {
            var feeder = _owner.Selected;
            float x = _hero.X + 20, y = _hero.Y + 66;
            string status = feeder is null ? "Нет кормушек" : _owner._system.State.SimulationPaused ? "На паузе" :
                feeder.IsHopperEmpty() ? "Бак пуст" : _owner._scene.IsDispensing ? "Идёт выдача" : _owner._scene.IsEating ? "Кот ест" : feeder.HopperGrams < feeder.CapacityGrams * .15m ? "Мало корма" : "Ожидание";
            using (var dot = new SolidBrush(feeder is null || feeder.HopperGrams < feeder.CapacityGrams * .15m || feeder.IsHopperEmpty() || _owner._system.State.SimulationPaused ? Orange : Olive))
                g.FillEllipse(dot, x + _owner._selector.Width / _scale + 16, _hero.Y + 29, 12, 12);
            Draw(g, status, x + _owner._selector.Width / _scale + 36, _hero.Y + 24, 14, true, Ink, 180);

            var next = feeder is null ? null : _owner._system.Schedules.GetNextFeeding(feeder.Id);
            string title = feeder is null ? "Добавьте кормушку" : next is null ? "Расписание не задано" : "Следующее кормление";
            Draw(g, title, x, y, _w < 470 ? 17 : 19, true, Ink, _narrow ? _hero.Width - 40 : _hero.Width * .40f);
            if (feeder is null)
                Draw(g, "Перейдите в раздел «Кормушки», чтобы добавить устройство", x, y + 38, 14, false, Ink, _hero.Width * .38f);
            if (next is { } upcoming)
            {
                string time = upcoming.Time.ToString("HH:mm");
                float timeFont = _narrow ? 48 : Math.Clamp(_hero.Height * .245f, 52, 86);
                Draw(g, time, x - timeFont * .07f, y + 22, timeFont, true, Ink, Math.Min(290, _hero.Width * .39f));
                var delay = upcoming.Time - _owner._system.State.SimulationTime;
                string countdown = delay <= TimeSpan.Zero ? "скоро" : delay.TotalDays >= 1
                    ? $"через {(int)delay.TotalDays} дн. {delay.Hours} ч"
                    : delay.TotalHours >= 1 ? $"через {(int)delay.TotalHours} ч {delay.Minutes} мин"
                    : $"через {Math.Max(0, (int)Math.Ceiling(delay.TotalMinutes))} мин";
                float cx = x + timeFont * 2.64f + 16;
                float cy = y + 22 + (timeFont - 18) * .67f;
                Draw(g, countdown, cx, cy, 18, true, Ink, 200);
            }
            else if (feeder is not null)
            {
                Draw(g, _owner.IsAdmin ? "Владелец ещё не назначил расписание" : "Добавьте время кормления в разделе расписаний", x, y + 40, 14, false, Ink, _hero.Width * .36f);

            }
        }

        private void DrawLower(Graphics g)
        {
            float mid = _lower.X + _lower.Width / 2;
            Draw(g, "Сегодня", _lower.X, _lower.Y, _narrow ? 19 : 26, true, Ink, 170);
            Draw(g, "Запасы корма", mid + 20, _lower.Y, _narrow ? 19 : 26, true, Ink, 240);
            using var pen = new Pen(Line);
            g.DrawLine(pen, mid, _lower.Y, mid, _lower.Bottom);
            var now = _owner._system.State.SimulationTime;
            var events = _owner._feeders.SelectMany(feeder => _owner._system.Schedules
                    .GetUpcomingFeedings(feeder.Id, 8).Select(item => (Feeder: feeder, item.Time, item.Feeding)))
                .Where(item => item.Time.Date == now.Date).OrderBy(item => item.Time).Take(3).ToList();
            if (events.Count == 0)
                Draw(g, "На сегодня кормлений нет", _lower.X, _lower.Y + 52, 15, false, Ink, _lower.Width / 2 - 25);
            for (int i = 0; i < events.Count; i++)
            {
                var item = events[i]; float y = _lower.Y + 48 + i * Math.Clamp((_lower.Height - 48) / 3, 41, 66);
                using var dot = new SolidBrush(i == 0 ? Orange : Color.FromArgb(179, 157, 145));
                g.FillEllipse(dot, _lower.X + 2, y + 7, 11, 11);
                Draw(g, item.Time.ToString("HH:mm"), _lower.X + 23, y, 17, true, Ink, 66);
                Draw(g, item.Feeder.Name, _lower.X + 94, y, 16, false, Ink, Math.Max(45, _lower.Width / 2 - 194));
                decimal grams = item.Feeder.Type == FeederType.Portioner
                    ? item.Feeding.Portions * item.Feeder.PortionGrams : item.Feeding.TargetGrams;
                Draw(g, $"{grams:0.##} г", mid - 84, y, 16, true, Ink, 78);
                g.DrawLine(pen, _lower.X, y + 36, mid - 16, y + 36);
            }
            for (int i = 0; i < Math.Min(3, _owner._feeders.Count); i++)
            {
                var feeder = _owner._feeders[i]; float y = _lower.Y + 50 + i * Math.Clamp((_lower.Height - 50) / 3, 52, 82);
                float x = mid + 20, width = _lower.Right - x;
                Draw(g, feeder.Name, x, y, 16, true, Ink, width * .54f);
                Draw(g, $"{feeder.HopperGrams:0.##} из {feeder.CapacityGrams:0.##} г", x + width * .54f, y, 14, false, Ink, width * .46f);
                using var track = new SolidBrush(Color.FromArgb(231, 222, 213));
                using var fill = new SolidBrush(Olive);
                using var trackPath = LapkaTheme.Rounded(new RectangleF(x, y + 27, width, 11), 6);
                g.FillPath(track, trackPath);
                float ratio = feeder.CapacityGrams > 0 ? (float)Math.Clamp(feeder.HopperGrams / feeder.CapacityGrams, 0, 1) : 0;
                if (ratio > 0)
                {
                    using var fillPath = LapkaTheme.Rounded(new RectangleF(x, y + 27, Math.Max(1, width * ratio), 11), 6);
                    g.FillPath(fill, fillPath);
                }
            }
        }

        private static void Draw(Graphics g, string text, float x, float y, float size, bool bold, Color color, float maxWidth)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(color);
            using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            g.DrawString(text, font, brush, new RectangleF(x, y, Math.Max(1, maxWidth), size * 1.55f), format);
        }
    }
}

internal sealed class OwnerActionButton : Button
{
    private readonly bool _primary;
    private bool _hover;
    private int D(float value) => (int)Math.Round(value * DeviceDpi / 96f);
    public OwnerActionButton(bool primary)
    {
        _primary = primary;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = LapkaTheme.Font(13, true);
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var ink = Color.FromArgb(50, 21, 37);
        e.Graphics.Clear(Parent?.BackColor ?? Color.FromArgb(249, 207, 137));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = LapkaTheme.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 9 * DeviceDpi / 96f);
        using var fill = new SolidBrush(!Enabled ? Color.FromArgb(235, 225, 214) : _primary ? (_hover ? Color.FromArgb(86, 39, 61) : ink) : Color.FromArgb(252, 249, 243));
        using var border = new Pen(ink, 1.5f);
        e.Graphics.FillPath(fill, shape);
        e.Graphics.DrawPath(border, shape);
        Color textColor = !Enabled ? Color.FromArgb(137, 122, 114) : _primary ? Color.White : ink;
        var textBounds = ClientRectangle;
        if (_primary && Text == "Покормить")
        {
            using var bowl = new GraphicsPath();
            bowl.AddArc(D(15), D(16), D(23), D(9), 180, 180);
            bowl.AddLine(D(38), D(20), D(35), D(28));
            bowl.AddLine(D(35), D(28), D(18), D(28));
            bowl.AddLine(D(18), D(28), D(15), D(20));
            using var bowlPen = new Pen(textColor, Math.Max(1f, 1.8f * DeviceDpi / 96f))
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            e.Graphics.DrawPath(bowlPen, bowl);
            e.Graphics.DrawLine(bowlPen, D(15), D(20), D(38), D(20));
            textBounds = new Rectangle(D(42), 0, Math.Max(0, Width - D(46)), Height);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4));
    }
}

