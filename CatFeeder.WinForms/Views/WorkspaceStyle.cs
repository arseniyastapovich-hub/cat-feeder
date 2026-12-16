using System.Drawing.Drawing2D;
using CatFeeder.WinForms.Visualization;

namespace CatFeeder.WinForms.Views;

internal static class WorkspaceStyle
{
    internal static int Scale(Control c, int n) => (int)Math.Round(n * c.DeviceDpi / 96f);
    internal static Label Label(string text, float size = 11, bool bold = false, Color? color = null) =>
        new() { Text = text, Font = LapkaTheme.Font(size, bold), ForeColor = color ?? LapkaTheme.Text,
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
    internal static Button Button(string text, bool primary, Action click)
    {
        var b = new Button { Text = text, Height = 42, AutoSize = true, MinimumSize = new Size(92, 42), Margin = new Padding(0, 0, 8, 8) };
        LapkaTheme.StyleButton(b, primary);
        b.Click += (_, _) => click();
        return b;
    }
    internal static FlowLayoutPanel Column() => new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
        Dock = DockStyle.Fill, BackColor = LapkaTheme.Background, Padding = new Padding(0, 0, 8, 8)
    };
    internal static void StyleGrid(DataGridView grid)
    {
        grid.Font = LapkaTheme.Font(11);
        grid.EnableHeadersVisualStyles = false;
        grid.BackgroundColor = LapkaTheme.Background;
        grid.GridColor = LapkaTheme.Border;
        grid.ColumnHeadersDefaultCellStyle.BackColor = LapkaTheme.AccentLight;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = LapkaTheme.Text;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = LapkaTheme.AccentLight;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = LapkaTheme.Text;
        grid.DefaultCellStyle.BackColor = LapkaTheme.Surface;
        grid.DefaultCellStyle.ForeColor = LapkaTheme.Text;
        grid.DefaultCellStyle.SelectionBackColor = LapkaTheme.AccentLight;
        grid.DefaultCellStyle.SelectionForeColor = LapkaTheme.AccentDark;
        void SizeRows()
        {
            if (!grid.Visible) return;
            int h = Scale(grid, 42);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = h;
            grid.RowTemplate.Height = h;
            foreach (DataGridViewRow row in grid.Rows) row.Height = h;
        }
        grid.VisibleChanged += (_, _) => SizeRows();
    }
    internal static void AddLine(FlowLayoutPanel p, string text, float size, int height, bool bold = false, Color? color = null)
    {
        var l = Label(text, size, bold, color);
        l.Width = Math.Max(120, p.ClientSize.Width - p.Padding.Horizontal - 12);
        l.Height = Scale(p, height);
        p.Controls.Add(l);
    }
    internal static void FitColumn(FlowLayoutPanel p)
    {
        void FitChild(Control child)
        {
            int w = Math.Max(120, p.ClientSize.Width - p.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 2);
            if (child is Label || child is MasterRow || child is HistoryEventRow || child is Panel || child is LapkaScene || child is BrandEmptyView || child is Visualization.FeederSceneControl || child is ScheduleTimelineRow) child.Width = w;
        }
        p.Resize += (_, _) => { foreach (Control child in p.Controls) FitChild(child); };
        p.ControlAdded += (_, e) => { if (e.Control is not null) FitChild(e.Control); };
    }
}

public sealed record MasterItem(Guid Id, string Title, string Subtitle, string Foot, decimal? Level = null);

internal sealed class MasterRow : Control
{
    internal MasterItem Item { get; }
    internal bool Selected { get; set; }
    private bool _hover;
    internal MasterRow(MasterItem item)
    {
        Item = item;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        Height = 100;
        Margin = new Padding(0, 0, 0, 6);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleName = item.Title;
        AccessibleRole = AccessibleRole.PushButton;
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int d(int n) => WorkspaceStyle.Scale(this, n);
        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        if (r.Width < 2 || r.Height < 2) return;
        using var shape = LapkaTheme.Rounded(r, d(12));
        using var fill = new SolidBrush(Selected ? LapkaTheme.AccentLight : _hover ? LapkaTheme.Peach : LapkaTheme.Surface);
        g.FillPath(fill, shape);
        using var pen = new Pen(Selected || Focused ? LapkaTheme.Accent : LapkaTheme.Border, Selected ? d(2) : 1);
        g.DrawPath(pen, shape);
        using var marker = new SolidBrush(Selected ? LapkaTheme.Accent : LapkaTheme.Warm);
        g.FillEllipse(marker, d(14), d(18), d(8), d(8));
        using var title = LapkaTheme.Font(12, true);
        using var small = LapkaTheme.Font(9.5f);
        TextRenderer.DrawText(g, Item.Title, title, new Rectangle(d(50), d(8), Width - d(60), d(27)), LapkaTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, Item.Subtitle, small, new Rectangle(d(50), d(34), Width - d(60), d(22)), LapkaTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, Item.Foot, small, new Rectangle(d(13), d(59), Width - d(26), d(23)), LapkaTheme.Accent,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Item.Level is decimal level)
        {
            using var track = new SolidBrush(LapkaTheme.Border);
            using var bar = new SolidBrush(LapkaTheme.Accent);
            g.FillRectangle(track, d(13), Height - d(9), Math.Max(1, Width - d(26)), d(3));
            g.FillRectangle(bar, d(13), Height - d(9), (float)Math.Clamp(level, 0, 1) * Math.Max(1, Width - d(26)), d(3));
        }
    }
}

public abstract class MasterWorkspace : UserControl
{
    protected readonly CatFeeder.Core.Services.CatFeederSystem System;
    protected readonly CatFeeder.Core.Models.User User;
    protected readonly FlowLayoutPanel Detail = WorkspaceStyle.Column();
    protected Guid? SelectedId { get; private set; }
    public event Action<string, Guid?>? ActionRequested;
    protected void Request(string key, Guid? id = null) => ActionRequested?.Invoke(key, id);
    private readonly FlowLayoutPanel _list = WorkspaceStyle.Column();
    private TextBox? _search;
    private readonly FlowLayoutPanel _actions = new() { Dock = DockStyle.Fill, WrapContents = false };
    private readonly List<Button> _selectionActions = new();
    private IReadOnlyList<MasterItem> _items = Array.Empty<MasterItem>();
    private bool _ready;
    protected MasterWorkspace(CatFeeder.Core.Services.CatFeederSystem system, CatFeeder.Core.Models.User user, string title, bool searchable = false)
    {
        System = system; User = user;
        Dock = DockStyle.Fill; BackColor = LapkaTheme.Background;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var heading = WorkspaceStyle.Label(title, 23, true); heading.Dock = DockStyle.Fill;
        root.Controls.Add(heading, 0, 0); root.Controls.Add(_actions, 0, 1);
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        _list.Margin = new Padding(0, 0, 12, 0);
        Detail.Margin = new Padding(8, 0, 0, 0);
        if (searchable)
        {
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 12, 0) };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _search = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Поиск кормушки", BorderStyle = BorderStyle.FixedSingle,
                Font = LapkaTheme.Font(11), ForeColor = LapkaTheme.Text, BackColor = LapkaTheme.Surface };
            _search.TextChanged += (_, _) => RefreshData();
            _list.Margin = Padding.Empty;
            left.Controls.Add(_search, 0, 0); left.Controls.Add(_list, 0, 1);
            split.Controls.Add(left, 0, 0);
        }
        else split.Controls.Add(_list, 0, 0);
        split.Controls.Add(Detail, 1, 0);
        root.Controls.Add(split, 0, 2); Controls.Add(root);
        WorkspaceStyle.FitColumn(_list); WorkspaceStyle.FitColumn(Detail);
    }
    protected void AddAction(string text, string key, bool primary = false)
    {
        bool needsSelection = key is not ("new-schedule" or "import-schedule" or "register-owner" or "add-feeder");
        var button = WorkspaceStyle.Button(text, primary, () => Request(key, needsSelection ? SelectedId : null));
        _actions.Controls.Add(button);
        if (needsSelection) _selectionActions.Add(button);
    }
    protected abstract IReadOnlyList<MasterItem> GetItems();
    protected abstract void RenderDetail(Guid? id);
    protected virtual void UpdateDetail(Guid? id) { }
    public void RefreshData()
    {
        if (IsDisposed) return;
        var items = GetItems();
        if (_search?.Text.Trim() is { Length: > 0 } query)
            items = items.Where(i => $"{i.Title} {i.Subtitle} {i.Foot}".Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
        bool changed = !_ready || !_items.SequenceEqual(items);
        if (changed)
        {
            _items = items;
            if (!SelectedId.HasValue || !items.Any(i => i.Id == SelectedId.Value)) SelectedId = items.FirstOrDefault()?.Id;
            _list.SuspendLayout();
            try
            {
                foreach (Control c in _list.Controls.Cast<Control>().ToArray()) c.Dispose();
                foreach (var item in items)
                {
                    var row = new MasterRow(item) { Width = Math.Max(120, _list.ClientSize.Width - 24), Selected = item.Id == SelectedId };
                    row.Click += (_, _) => SelectItem(item.Id);
                    _list.Controls.Add(row);
                }
                if (items.Count == 0) WorkspaceStyle.AddLine(_list, "Пока нет записей", 13, 48, true, LapkaTheme.Muted);
            }
            finally { _list.ResumeLayout(); }
            if (!_ready || SelectedId != _renderedId) RenderSelected();
            else UpdateDetail(SelectedId);
            foreach (var b in _selectionActions) b.Enabled = SelectedId.HasValue;
            _ready = true;
        }
        else UpdateDetail(SelectedId);
    }
    private Guid? _renderedId;
    public void SelectItem(Guid id)
    {
        if (SelectedId == id || !_items.Any(item => item.Id == id)) return;
        SelectedId = id;
        foreach (var row in _list.Controls.OfType<MasterRow>()) { row.Selected = row.Item.Id == id; row.Invalidate(); }
        RenderSelected();
    }
    protected void RenderSelected()
    {
        foreach (Control c in Detail.Controls.Cast<Control>().ToArray()) c.Dispose();
        Detail.Controls.Clear();
        _renderedId = SelectedId;
        RenderDetail(SelectedId);
    }
}


