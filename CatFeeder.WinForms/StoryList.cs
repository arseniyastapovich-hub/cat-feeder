using System.Drawing.Drawing2D;

namespace CatFeeder.WinForms;

// Общая отрисовка строк редакционного списка. Данные и действия передаются экраном.
public sealed record StoryEntry(string Title, string Detail, string Lead, StoryKind Kind, Guid? Id = null, float? Progress = null);
public enum StoryKind { Feeding, Stock, Event, Warning }

public sealed class StoryList : ScrollableControl
{
    private IReadOnlyList<StoryEntry> _items = Array.Empty<StoryEntry>();
    private readonly Font _titleFont = LapkaTheme.Font(11, true);
    private readonly Font _detailFont = LapkaTheme.Font(9.5f);
    public event Action<StoryEntry>? ItemClicked;
    public Guid? SelectedId { get; set; }
    private int D(float x) => (int)Math.Round(x * DeviceDpi / 96f);
    private int RowHeight => D(66);

    public StoryList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = LapkaTheme.Background;
        AutoScroll = true;
        TabStop = true;
    }

    public void SetItems(IEnumerable<StoryEntry> items)
    {
        var next = items.ToArray();
        if (_items.SequenceEqual(next)) return;
        _items = next;
        AutoScrollMinSize = new Size(0, RowHeight * next.Length);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int offset = AutoScrollPosition.Y;
        for (int i = 0; i < _items.Count; i++)
        {
            int y = offset + i * RowHeight;
            if (y + RowHeight < 0 || y > Height) continue;
            var item = _items[i];
            bool selected = item.Id.HasValue && item.Id == SelectedId;
            if (selected)
            {
                using var fill = new SolidBrush(LapkaTheme.AccentLight);
                using var shape = LapkaTheme.Rounded(new RectangleF(0, y + D(3), ClientSize.Width - D(2), RowHeight - D(6)), D(8));
                g.FillPath(fill, shape);
            }
            int x = D(12);
            Color color = item.Kind == StoryKind.Warning ? LapkaTheme.Error :
                item.Kind == StoryKind.Feeding ? LapkaTheme.Warm : LapkaTheme.Accent;
            using var pen = new Pen(color, D(1.7f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var icon = new RectangleF(x, y + D(15), D(26), D(26));
            DrawSymbol(g, pen, icon, item.Kind);
            int left = x + D(38);
            int width = Math.Max(0, ClientSize.Width - left - D(12));
            TextRenderer.DrawText(g, item.Title, _titleFont, new Rectangle(left, y + D(7), width, D(23)),
                LapkaTheme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, item.Detail, _detailFont, new Rectangle(left, y + D(30), width, D(21)),
                LapkaTheme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (item.Progress is float p)
            {
                using var track = new SolidBrush(LapkaTheme.Border);
                using var bar = new SolidBrush(color);
                g.FillRectangle(track, left, y + D(54), width, D(3));
                g.FillRectangle(bar, left, y + D(54), width * Math.Clamp(p, 0, 1), D(3));
            }
            else
            {
                using var line = new Pen(LapkaTheme.Border);
                g.DrawLine(line, left, y + RowHeight - 1, ClientSize.Width - D(8), y + RowHeight - 1);
            }
        }
    }

    private static void DrawSymbol(Graphics g, Pen pen, RectangleF r, StoryKind kind)
    {
        var state = g.Save();
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 24, r.Height / 24);
        float w = pen.Width * 24 / r.Width;
        using var p = new Pen(pen.Color, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        if (kind == StoryKind.Feeding)
        {
            g.DrawArc(p, 3, 5, 18, 12, 0, 180);
            g.DrawLine(p, 3, 11, 21, 11);
            g.DrawLine(p, 7, 19, 17, 19);
        }
        else if (kind == StoryKind.Stock)
        {
            g.DrawRectangle(p, 6, 5, 12, 15);
            g.DrawLine(p, 8, 10, 16, 10);
            g.DrawLine(p, 8, 14, 14, 14);
        }
        else if (kind == StoryKind.Warning)
        {
            g.DrawPolygon(p, new PointF[] { new(12, 3), new(22, 21), new(2, 21) });
            g.DrawLine(p, 12, 9, 12, 14); g.DrawLine(p, 12, 17, 12, 18);
        }
        else
        {
            g.DrawEllipse(p, 4, 4, 16, 16);
            g.DrawLine(p, 12, 7, 12, 12); g.DrawLine(p, 12, 12, 16, 14);
        }
        g.Restore(state);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int index = (e.Y - AutoScrollPosition.Y) / RowHeight;
        if (e.Button == MouseButtons.Left && index >= 0 && index < _items.Count) ItemClicked?.Invoke(_items[index]);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Enter && _items.Count > 0) { ItemClicked?.Invoke(_items[0]); e.Handled = true; }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { _titleFont.Dispose(); _detailFont.Dispose(); }
        base.Dispose(disposing);
    }
}
