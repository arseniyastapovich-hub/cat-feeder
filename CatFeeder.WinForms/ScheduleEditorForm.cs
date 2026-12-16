using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class ScheduleEditorForm : ScalableForm
{
    private readonly TextBox _nameBox;
    private readonly NumericUpDown _cycleBox;
    private readonly ListBox _events;
    private readonly Label _summary;
    private readonly Button _edit, _copy, _remove;
    private readonly Button _dayOne, _dayTwo;
    private readonly List<ScheduledFeeding> _feedings;
    private int _day = 1;

    public ScheduleEditorForm(string title, string name, int cycleDays, IEnumerable<ScheduledFeeding> feedings)
    {
        _feedings = feedings.Select(f => f.Clone()).ToList();
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(700, 500);
        MinimumSize = new Size(610, 440);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 6 };
        foreach (var style in new[] { new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 48),
            new RowStyle(SizeType.Absolute, 40), new RowStyle(SizeType.Percent, 100),
            new RowStyle(SizeType.Absolute, 50), new RowStyle(SizeType.Absolute, 48) })
            layout.RowStyles.Add(style);

        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.Controls.Add(new Label { Text = "Название", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        _nameBox = new TextBox { Text = name, MaxLength = 80, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 6) };
        fields.Controls.Add(_nameBox, 1, 0);
        layout.Controls.Add(fields, 0, 0);

        var days = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        days.Controls.Add(new Label { Text = "Цикл, дней", Width = 100, Height = 36, TextAlign = ContentAlignment.MiddleLeft });
        _cycleBox = new NumericUpDown { Minimum = 1, Maximum = 2, Value = Math.Clamp(cycleDays, 1, 2), Width = 65, Margin = new Padding(0, 7, 16, 0) };
        days.Controls.Add(_cycleBox);
        var dayOne = _dayOne = new Button { Text = "День 1", Width = 88, Height = 34 };
        var dayTwo = _dayTwo = new Button { Text = "День 2", Width = 88, Height = 34 };
        days.Controls.Add(dayOne); days.Controls.Add(dayTwo);
        layout.Controls.Add(days, 0, 1);
        dayOne.Click += (_, _) => { _day = 1; RefreshEvents(); UpdateDays(); };
        dayTwo.Click += (_, _) => { _day = 2; RefreshEvents(); UpdateDays(); };
        _cycleBox.ValueChanged += (_, _) =>
        {
            if (_cycleBox.Value == 1 && _feedings.Any(f => f.Day > 1))
            {
                var answer = MessageBox.Show(this, "Удалить кормления второго дня для перехода к однодневному циклу?",
                    "Изменение цикла", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) { _cycleBox.Value = 2; return; }
                _feedings.RemoveAll(f => f.Day > 1);
            }
            if (_cycleBox.Value == 1) _day = 1;
            RefreshEvents(); UpdateDays();
        };
        _summary = new Label { Dock = DockStyle.Fill, ForeColor = LapkaTheme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(_summary, 0, 2);
        _events = new ListBox { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 48, IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = LapkaTheme.Surface };
        _events.DrawItem += DrawEvent;
        _events.DoubleClick += (_, _) => EditEntry(false);
        _events.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) { RemoveEntry(); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Enter) { EditEntry(false); e.SuppressKeyPress = true; }
        };
        layout.Controls.Add(_events, 0, 3);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
        var add = new Button { Text = "Добавить", Width = 110, Height = 36 };
        add.Click += (_, _) => AddEntry();
        _edit = new Button { Text = "Изменить", Width = 110, Height = 36 };
        _copy = new Button { Text = "Копировать", Width = 120, Height = 36 };
        _remove = new Button { Text = "Удалить", Width = 100, Height = 36 };
        _edit.Click += (_, _) => EditEntry(false);
        _copy.Click += (_, _) => EditEntry(true);
        _remove.Click += (_, _) => RemoveEntry();
        actions.Controls.AddRange(new Control[] { add, _edit, _copy, _remove });
        layout.Controls.Add(actions, 0, 4);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var save = new Button { Text = "Сохранить", Width = 120, Height = 38 };
        var cancel = new Button { Text = "Отмена", Width = 100, Height = 38, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) => SaveAndClose();
        bottom.Controls.Add(save); bottom.Controls.Add(cancel);
        layout.Controls.Add(bottom, 0, 5);
        Controls.Add(layout);
        AcceptButton = save; CancelButton = cancel;
        DialogTheme.Apply(this);
        Load += (_, _) => _events.ItemHeight = LogicalToDeviceUnits(48);
        LapkaTheme.StyleButton(add, true);
        _events.SelectedIndexChanged += (_, _) => UpdateActions();
        UpdateDays(); RefreshEvents();
    }

    public string ScheduleName { get; private set; } = string.Empty;
    public int CycleDays { get; private set; } = 1;
    public IReadOnlyList<ScheduledFeeding> Feedings => _feedings.Select(f => f.Clone()).ToList();

    private void UpdateDays()
    {
        _dayTwo.Enabled = _cycleBox.Value >= 2;
        LapkaTheme.StyleButton(_dayOne, _day == 1);
        LapkaTheme.StyleButton(_dayTwo, _day == 2);
    }

    private void DrawEvent(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || _events.Items[e.Index] is not ScheduledFeeding feeding) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var bg = new SolidBrush(selected ? LapkaTheme.AccentLight : LapkaTheme.Surface);
        e.Graphics.FillRectangle(bg, e.Bounds);
        float scale = DeviceDpi / 96f;
        var timeRect = new Rectangle(e.Bounds.X + (int)(12 * scale), e.Bounds.Y, (int)(85 * scale), e.Bounds.Height);
        using var font = LapkaTheme.Font(15, true);
        TextRenderer.DrawText(e.Graphics, feeding.Time.ToString("HH:mm"), font, timeRect, LapkaTheme.Accent,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        var info = new Rectangle(timeRect.Right + (int)(12 * scale), e.Bounds.Y, Math.Max(0, e.Bounds.Width - timeRect.Width - (int)(30 * scale)), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, $"Порций: {feeding.Portions} · масса для шнека: {feeding.TargetGrams:0.###} г",
            Font, info, LapkaTheme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        using var line = new Pen(LapkaTheme.Border);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }

    private void UpdateActions() => _edit.Enabled = _copy.Enabled = _remove.Enabled = _events.SelectedItem is ScheduledFeeding;

    private void RefreshEvents(ScheduledFeeding? selected = null)
    {
        UpdateDays();
        selected ??= _events.SelectedItem as ScheduledFeeding;
        _events.BeginUpdate();
        _events.Items.Clear();
        foreach (var f in _feedings.Where(f => f.Day == _day).OrderBy(f => f.Time)) _events.Items.Add(f);
        _events.EndUpdate();
        if (selected is not null && _events.Items.Contains(selected)) _events.SelectedItem = selected;
        else if (_events.Items.Count > 0) _events.SelectedIndex = 0;
        _summary.Text = $"День {_day} · {_events.Items.Count} кормлений   /   Всего в цикле: {_feedings.Count}";
        UpdateActions();
    }

    private void AddEntry()
    {
        using var dialog = new FeedingEntryForm((int)_cycleBox.Value, new ScheduledFeeding { Id = Guid.NewGuid(), Day = _day,
            Time = new TimeOnly(8, 0), Portions = 1, TargetGrams = 20 });
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is null) return;
        _feedings.Add(dialog.Result); _day = dialog.Result.Day; RefreshEvents(dialog.Result);
    }

    private void EditEntry(bool copy)
    {
        if (_events.SelectedItem is not ScheduledFeeding selected) return;
        var entry = selected.Clone();
        if (copy) entry.Id = Guid.NewGuid();
        using var dialog = new FeedingEntryForm((int)_cycleBox.Value, entry);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is null) return;
        if (copy) _feedings.Add(dialog.Result);
        else _feedings[_feedings.IndexOf(selected)] = dialog.Result;
        _day = dialog.Result.Day; RefreshEvents(dialog.Result);
    }

    private void RemoveEntry()
    {
        if (_events.SelectedItem is not ScheduledFeeding selected) return;
        if (MessageBox.Show(this, $"Удалить кормление в {selected.Time:HH:mm}?", "Удаление кормления",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        _feedings.Remove(selected); RefreshEvents();
    }

    private void SaveAndClose()
    {
        string name = _nameBox.Text.Trim();
        if (name.Length == 0) { MessageBox.Show(this, "Введите название расписания.", "Проверка"); _nameBox.Focus(); return; }
        if (_feedings.Count == 0) { MessageBox.Show(this, "Добавьте хотя бы одно кормление.", "Проверка"); return; }
        var duplicate = _feedings.GroupBy(f => (f.Day, f.Time)).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            MessageBox.Show(this, $"Время {duplicate.Key.Time:HH:mm} в дне {duplicate.Key.Day} указано несколько раз.", "Проверка");
            _day = duplicate.Key.Day; RefreshEvents(duplicate.First()); return;
        }
        ScheduleName = name; CycleDays = (int)_cycleBox.Value; DialogResult = DialogResult.OK; Close();
    }
}


public sealed class FeedingEntryForm : ScalableForm
{
    private readonly NumericUpDown _dayBox;
    private readonly DateTimePicker _timePicker;
    private readonly NumericUpDown _portionsBox;
    private readonly NumericUpDown _targetBox;

    public FeedingEntryForm(int cycleDays, ScheduledFeeding? existing)
    {
        Text = existing is null ? "Новая запись кормления" : "Запись кормления";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(420, 250);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        AddRowLabel(layout, 0, "День цикла:");
        _dayBox = new NumericUpDown
        {
            Minimum = 1,
            Maximum = cycleDays,
            Value = Math.Clamp(existing?.Day ?? 1, 1, cycleDays),
            Width = 90
        };
        layout.Controls.Add(_dayBox, 1, 0);

        AddRowLabel(layout, 1, "Время:");
        _timePicker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Width = 110,
            Value = DateTime.Today.Add((existing?.Time ?? new TimeOnly(8, 0)).ToTimeSpan())
        };
        layout.Controls.Add(_timePicker, 1, 1);

        AddRowLabel(layout, 2, "Порций дозатора:");
        _portionsBox = new NumericUpDown
        {
            Minimum = 1,
            Maximum = int.MaxValue,
            Value = existing?.Portions ?? 1,
            Width = 110
        };
        layout.Controls.Add(_portionsBox, 1, 2);

        AddRowLabel(layout, 3, "Масса для шнека, г:");
        _targetBox = new NumericUpDown
        {
            Minimum = Math.Min(0.001m, existing?.TargetGrams ?? 0.001m),
            Maximum = Math.Max(100_000m, existing?.TargetGrams ?? 20m),
            DecimalPlaces = Math.Max(3, (int)(existing?.TargetGrams ?? 20m).Scale),
            Increment = 5m,
            Value = existing?.TargetGrams ?? 20m,
            Width = 130,
            ThousandsSeparator = true
        };
        layout.Controls.Add(_targetBox, 1, 3);

        var hint = new Label
        {
            Text = "Используются параметры, соответствующие типу кормушки.",
            ForeColor = Color.FromArgb(100, 110, 120),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(hint, 0, 4);
        layout.SetColumnSpan(hint, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };
        var okButton = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Width = 100,
            Height = 32
        };
        var cancelButton = new Button
        {
            Text = "Отмена",
            DialogResult = DialogResult.Cancel,
            Width = 100,
            Height = 32
        };
        okButton.Click += (_, _) =>
        {
            Result = new ScheduledFeeding
            {
                Id = existing?.Id ?? Guid.NewGuid(),
                Day = (int)_dayBox.Value,
                Time = new TimeOnly(_timePicker.Value.Hour, _timePicker.Value.Minute),
                Portions = (int)_portionsBox.Value,
                TargetGrams = _targetBox.Value
            };
        };
        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        DialogTheme.Apply(this);
    }

    public ScheduledFeeding? Result { get; private set; }

    private static void AddRowLabel(TableLayoutPanel layout, int row, string text)
    {
        layout.Controls.Add(
            new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            row);
    }
}
