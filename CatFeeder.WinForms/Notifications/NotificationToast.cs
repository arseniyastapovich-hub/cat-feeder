using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Notifications;

public static class NotificationToast
{
    private static readonly List<Form> Active = new();
    public static void Show(Control owner, AppNotification notification)
    {
        if (owner.IsDisposed || !owner.IsHandleCreated || !InterfaceSettings.Allows(notification)) return;
        var toast = new ToastWindow(notification);
        var host = owner.FindForm()!;
        var area = host.RectangleToScreen(host.ClientRectangle);
        var y = area.Bottom - toast.Height - 16;
        var occupied = Active.Where(f => !f.IsDisposed && f.Tag is Rectangle r && r == area)
            .Select(f => f.Bounds).ToList();
        while (y >= area.Top + 16 &&
               occupied.Any(b => b.IntersectsWith(new Rectangle(area.Right - toast.Width - 16, y, toast.Width, toast.Height + 8))))
            y -= toast.Height + 8;
        if (y < area.Top + 16) y = area.Bottom - toast.Height - 16;
        toast.Tag = area;
        toast.Location = new Point(area.Right - toast.Width - 16, y);
        Active.Add(toast);
        toast.FormClosed += (_, _) => Active.Remove(toast);
        toast.Show(owner.FindForm());
    }

    private sealed class ToastWindow : Form
    {
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 6000 };
        protected override bool ShowWithoutActivation => true;

        internal ToastWindow(AppNotification notification)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = false;
            ClientSize = new Size(350, 104);
            BackColor = LapkaTheme.Surface;
            using (var shape = LapkaTheme.Rounded(new RectangleF(0, 0, Width, Height), 12))
                Region = new Region(shape);
            var accent = new Panel
            {
                Dock = DockStyle.Left, Width = 5,
                BackColor = notification.Severity == NotificationSeverity.Critical ? LapkaTheme.Error :
                    notification.Severity == NotificationSeverity.Warning ? LapkaTheme.Warning : LapkaTheme.Accent
            };
            var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 8, 8) };
            var title = new Label
            {
                Text = notification.Title, Font = LapkaTheme.Font(11, true),
                ForeColor = LapkaTheme.Text, Dock = DockStyle.Top, Height = 25
            };
            var message = new Label
            {
                Text = notification.Message, Font = LapkaTheme.Font(9),
                ForeColor = LapkaTheme.Muted, Dock = DockStyle.Fill
            };
            content.Controls.Add(message);
            content.Controls.Add(title);
            Controls.Add(content);
            Controls.Add(accent);
            _timer.Tick += (_, _) => Close();
            Shown += (_, _) => _timer.Start();
            FormClosed += (_, _) => _timer.Dispose();
        }
    }
}
