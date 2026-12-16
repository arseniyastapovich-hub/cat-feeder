using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Notifications;

public sealed class NotificationCenter : ScalableForm
{
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly InterfacePreferences _preferences;
    private readonly ListBox _list;
    private readonly Label _details;
    private readonly Label _count;

    private sealed record EventRow(AppNotification Notice, IReadOnlyList<string> Keys, string Feeder);

    public NotificationCenter(CatFeederSystem system, User user)
    {
        _system = system; _user = user;
        _preferences = InterfaceSettings.For(system.State, user.Id);
        if (!_preferences.NotificationHistoryInitialized)
        {
            foreach (var n in GetNotifications(system, user).Where(n =>
                         n.Key.StartsWith("journal:", StringComparison.Ordinal) || n.Key.StartsWith("operation:", StringComparison.Ordinal)))
                _preferences.ReadNotificationKeys.Add(n.Key);
            _preferences.NotificationHistoryInitialized = true;
        }
        Text = "Центр уведомлений";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; MinimizeBox = false;
        ClientSize = new Size(680, 440); MinimumSize = new Size(520, 340);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        _count = new Label { Dock = DockStyle.Fill, ForeColor = LapkaTheme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(_count, 0, 0);
        _list = new ListBox { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 72,
            IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = LapkaTheme.Surface };
        _list.DrawItem += DrawRow;
        Load += (_, _) => _list.ItemHeight = LogicalToDeviceUnits(72);
        _list.SelectedIndexChanged += (_, _) => MarkSelectionRead();
        layout.Controls.Add(_list, 0, 1);
        _details = new Label { Dock = DockStyle.Fill, ForeColor = LapkaTheme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(_details, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var close = new Button { Text = "Закрыть", DialogResult = DialogResult.OK, Width = 100, Height = 36 };
        var refresh = new Button { Text = "Обновить", Width = 110, Height = 36 };
        var read = new Button { Text = "Прочитать все", Width = 130, Height = 36 };
        refresh.Click += (_, _) => RefreshNotifications();
        read.Click += (_, _) =>
        {
            foreach (EventRow row in _list.Items)
                foreach (string key in row.Keys) _preferences.ReadNotificationKeys.Add(key);
            UpdateCount(); _list.Invalidate();
        };
        buttons.Controls.Add(close); buttons.Controls.Add(refresh); buttons.Controls.Add(read);
        layout.Controls.Add(buttons, 0, 3);
        Controls.Add(layout); AcceptButton = close; CancelButton = close;
        DialogTheme.Apply(this);
        RefreshNotifications();
    }

    public static IReadOnlyList<AppNotification> GetNotifications(CatFeederSystem system, User user) =>
        NotificationService.GetNotifications(system, user);

    public void RefreshNotifications()
    {
        string? selectedKey = (_list.SelectedItem as EventRow)?.Notice.Key;
        var notices = GetNotifications(_system, _user);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var group in notices.GroupBy(n => (n.Title, n.Message, n.Severity, n.FeederId, Minute: n.Timestamp.Ticks / TimeSpan.TicksPerMinute)))
        {
            var n = group.First();
            string feeder = _system.State.Feeders.FirstOrDefault(f => f.Id == n.FeederId)?.Name ?? "Система";
            _list.Items.Add(new EventRow(n, group.Select(x => x.Key).ToList(), feeder));
        }
        _list.EndUpdate();
        if (selectedKey is not null)
            foreach (EventRow row in _list.Items)
                if (row.Keys.Contains(selectedKey)) { _list.SelectedItem = row; break; }
        _details.Text = _list.Items.Count == 0 ? "Уведомлений пока нет." : "Выберите событие для просмотра.";
        if (_list.SelectedItem is EventRow selected) _details.Text = selected.Notice.Message;
        UpdateCount();
    }

    private void MarkSelectionRead()
    {
        if (_list.SelectedItem is not EventRow row) return;
        foreach (var key in row.Keys) _preferences.ReadNotificationKeys.Add(key);
        _details.Text = row.Notice.Message;
        UpdateCount(); _list.Invalidate();
    }

    private void UpdateCount()
    {
        int unread = _list.Items.Cast<EventRow>().Count(row => row.Keys.Any(k => !_preferences.ReadNotificationKeys.Contains(k)));
        _count.Text = $"События · {_list.Items.Count}     /     Не прочитано: {unread}";
    }

    private void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || _list.Items[e.Index] is not EventRow row) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        bool unread = row.Keys.Any(k => !_preferences.ReadNotificationKeys.Contains(k));
        using var bg = new SolidBrush(selected ? LapkaTheme.AccentLight : LapkaTheme.Surface);
        e.Graphics.FillRectangle(bg, e.Bounds);
        float s = DeviceDpi / 96f;
        int x = e.Bounds.Left + (int)(12 * s), y = e.Bounds.Top;
        var color = row.Notice.Severity switch { NotificationSeverity.Critical => LapkaTheme.Error,
            NotificationSeverity.Warning => LapkaTheme.Warning, _ => LapkaTheme.Accent };
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var icon = new SolidBrush(color);
        e.Graphics.FillEllipse(icon, x, y + 15 * s, 30 * s, 30 * s);
        using var iconFont = LapkaTheme.Font(12, true);
        TextRenderer.DrawText(e.Graphics, row.Notice.Severity == NotificationSeverity.Information ? "i" : "!", iconFont,
            new Rectangle(x, y + (int)(15 * s), (int)(30 * s), (int)(30 * s)), LapkaTheme.Surface,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        int start = x + (int)(44 * s);
        int width = Math.Max(0, e.Bounds.Right - start - (int)(12 * s));
        using var titleFont = LapkaTheme.Font(11, true);
        TextRenderer.DrawText(e.Graphics, row.Notice.Title + (unread ? "  •" : ""), titleFont,
            new Rectangle(start, y + (int)(5 * s), width, (int)(26 * s)), LapkaTheme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, $"{row.Feeder} · {row.Notice.Timestamp:dd.MM HH:mm} · {row.Notice.Message}",
            Font, new Rectangle(start, y + (int)(31 * s), width, (int)(34 * s)), LapkaTheme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        using var line = new Pen(LapkaTheme.Border);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }
}
