using CatFeeder.Core.Services;

namespace CatFeeder.WinForms.Notifications;

public static class NotificationToast
{
    public static void Show(Control owner, AppNotification notification)
    {
        if (owner.IsDisposed || !owner.IsHandleCreated || !InterfaceSettings.Allows(notification)) return;
        if (owner.FindForm() is not { } host) return;

        // Only the latest event floats above the page. History retains earlier events.
        host.Controls.OfType<ToastPanel>().FirstOrDefault()?.Dispose();
        var toast = new ToastPanel(notification);
        host.Controls.Add(toast);
        toast.BringToFront();
        toast.Position();
    }

    private sealed class ToastPanel : Panel
    {
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 6000 };
        private readonly Label title;
        private readonly Label message;
        private readonly Color accent;

        internal ToastPanel(AppNotification notification)
        {
            AutoSize = false;
            DoubleBuffered = true;
            BackColor = LapkaTheme.Surface;
            accent = notification.Severity switch
            {
                NotificationSeverity.Critical => LapkaTheme.Error,
                NotificationSeverity.Warning => LapkaTheme.Warning,
                _ => LapkaTheme.Accent
            };
            title = AddLine(notification.Title, LapkaTheme.Font(11, true), LapkaTheme.Text);
            message = AddLine(notification.Message, LapkaTheme.Font(10), LapkaTheme.Muted);
            Click += (_, _) => Dispose();
            timer.Tick += (_, _) => Dispose();
            timer.Start();
        }

        private Label AddLine(string text, Font font, Color color)
        {
            var line = new Label { Text = text, Font = font, ForeColor = color,
                UseMnemonic = false, AutoEllipsis = true, Margin = Padding.Empty };
            line.Click += (_, _) => Dispose();
            Controls.Add(line);
            return line;
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null) Parent.ClientSizeChanged += HostResized;
        }

        private void HostResized(object? sender, EventArgs e) => Position();

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            Position();
        }

        internal void Position()
        {
            if (Parent is not { } host || IsDisposed) return;
            int D(int value) => LogicalToDeviceUnits(value);
            int gap = D(14);
            int width = Math.Max(1, Math.Min(D(370), host.ClientSize.Width - 2 * gap));
            int textWidth = Math.Max(1, width - D(36));
            int top = D(12);
            int bottom = host.ClientSize.Height - D(48);
            using var g = CreateGraphics();
            int Measure(Label label) => TextRenderer.MeasureText(g, label.Text, label.Font,
                new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + D(3);
            int titleHeight = Measure(title);
            int messageY = top + titleHeight + D(4);
            int messageHeight = Math.Min(Measure(message), Math.Max(D(24), bottom - messageY - top - gap));
            int height = messageY + messageHeight + top;
            SetBounds(host.ClientSize.Width - width - gap, bottom - height, width, height);
            title.SetBounds(D(20), top, textWidth, titleHeight);
            message.SetBounds(D(20), messageY, textWidth, messageHeight);
            using var shape = LapkaTheme.Rounded(new RectangleF(0, 0, width, height), D(12));
            var previous = Region;
            Region = new Region(shape);
            previous?.Dispose();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var bar = new SolidBrush(accent);
            e.Graphics.FillRectangle(bar, 0, 0, LogicalToDeviceUnits(5), Height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (Parent != null) Parent.ClientSizeChanged -= HostResized;
                timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
