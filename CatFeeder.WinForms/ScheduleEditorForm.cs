using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class ScheduleEditorForm : Form
{
    private readonly TextBox _nameBox;
    private readonly NumericUpDown _cycleBox;
    private readonly DataGridView _grid;
    private readonly List<ScheduledFeeding> _feedings;

    public ScheduleEditorForm(
        string title,
        string name,
        int cycleDays,
        IEnumerable<ScheduledFeeding> feedings)
    {
        _feedings = feedings.Select(feeding => feeding.Clone()).ToList();

        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(700, 520);
        MinimumSize = new Size(620, 460);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        layout.Controls.Add(
            new Label
            {
                Text = "Название:",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            0);
        _nameBox = new TextBox
        {
            Dock = DockStyle.Fill,
            MaxLength = 80,
            Margin = new Padding(0, 6, 0, 6),
            Text = name
        };
        layout.Controls.Add(_nameBox, 1, 0);

        layout.Controls.Add(
            new Label
            {
                Text = "Цикл, дней:",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            1);
        _cycleBox = new NumericUpDown
        {
            Width = 90,
            Minimum = 1,
            Maximum = 2,
            Value = Math.Clamp(cycleDays, 1, 2),
            Margin = new Padding(0, 5, 0, 5)
        };
        _cycleBox.ValueChanged += (_, _) => UpdateCycleLength();
        layout.Controls.Add(_cycleBox, 1, 1);

        var gridLabel = new Label
        {
            Text = "Записи кормления:",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        };
        layout.Controls.Add(gridLabel, 0, 2);
        layout.SetColumnSpan(gridLabel, 2);

        _grid = new BufferedDataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "day",
            HeaderText = "День цикла",
            FillWeight = 20
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "time",
            HeaderText = "Время",
            FillWeight = 20
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "portions",
            HeaderText = "Порций дозатора",
            FillWeight = 25
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "target",
            HeaderText = "Масса для шнека, г",
            FillWeight = 35
        });
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                EditEntry();
            }
        };
        layout.Controls.Add(_grid, 0, 3);
        layout.SetColumnSpan(_grid, 2);

        var entryButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        var addButton = new Button { Text = "Добавить...", Width = 110, Height = 30 };
        addButton.Click += (_, _) => AddEntry();
        var editButton = new Button { Text = "Изменить...", Width = 110, Height = 30 };
        editButton.Click += (_, _) => EditEntry();
        var removeButton = new Button { Text = "Удалить", Width = 100, Height = 30 };
        removeButton.Click += (_, _) => RemoveEntry();
        entryButtons.Controls.Add(addButton);
        entryButtons.Controls.Add(editButton);
        entryButtons.Controls.Add(removeButton);
        layout.Controls.Add(entryButtons, 0, 4);
        layout.SetColumnSpan(entryButtons, 2);

        var bottomButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        var okButton = new Button
        {
            Text = "Сохранить",
            Width = 110,
            Height = 32
        };
        okButton.Click += (_, _) => SaveAndClose();
        var cancelButton = new Button
        {
            Text = "Отмена",
            DialogResult = DialogResult.Cancel,
            Width = 100,
            Height = 32
        };
        bottomButtons.Controls.Add(okButton);
        bottomButtons.Controls.Add(cancelButton);
        layout.Controls.Add(bottomButtons, 0, 5);
        layout.SetColumnSpan(bottomButtons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        RefreshGrid();
    }

    public string ScheduleName { get; private set; } = string.Empty;

    public int CycleDays { get; private set; } = 1;

    public IReadOnlyList<ScheduledFeeding> Feedings =>
        _feedings.Select(feeding => feeding.Clone()).ToList();

    private void AddEntry()
    {
        using var dialog = new FeedingEntryForm((int)_cycleBox.Value, null);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Result is not null)
        {
            _feedings.Add(dialog.Result);
            RefreshGrid();
        }
    }

    private void UpdateCycleLength()
    {
        var days = (int)_cycleBox.Value;
        var incompatible = _feedings.Where(feeding => feeding.Day > days).ToList();
        if (incompatible.Count == 0)
        {
            return;
        }

        var answer = MessageBox.Show(
            this,
            $"В расписании есть {incompatible.Count} кормлений во второй день. " +
            "Удалить их, чтобы продолжить с циклом в один день?",
            "Изменение цикла",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (answer == DialogResult.Yes)
        {
            _feedings.RemoveAll(feeding => feeding.Day > days);
            RefreshGrid();
            return;
        }

        _cycleBox.Value = 2;
    }

    private void EditEntry()
    {
        if (_grid.SelectedRows.Count == 0 ||
            _grid.SelectedRows[0].Tag is not ScheduledFeeding selected)
        {
            return;
        }

        using var dialog = new FeedingEntryForm((int)_cycleBox.Value, selected);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Result is not null)
        {
            var index = _feedings.IndexOf(selected);
            if (index >= 0)
            {
                _feedings[index] = dialog.Result;
            }

            RefreshGrid();
        }
    }

    private void RemoveEntry()
    {
        if (_grid.SelectedRows.Count == 0 ||
            _grid.SelectedRows[0].Tag is not ScheduledFeeding selected)
        {
            return;
        }

        _feedings.Remove(selected);
        RefreshGrid();
    }

    private void SaveAndClose()
    {
        var name = _nameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Введите название расписания.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _nameBox.Focus();
            return;
        }

        var cycle = (int)_cycleBox.Value;
        if (_feedings.Count == 0)
        {
            MessageBox.Show(this, "Добавьте хотя бы одно кормление.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_feedings.Any(feeding => feeding.Day > cycle))
        {
            MessageBox.Show(
                this,
                "В расписании есть записи для второго дня. Увеличьте цикл до 2 дней или удалите эти записи.",
                "Проверка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var duplicate = _feedings
            .GroupBy(feeding => (feeding.Day, TimeOnly.FromTimeSpan(feeding.Time.ToTimeSpan())))
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            MessageBox.Show(
                this,
                $"Время {duplicate.Key.Item2:HH:mm} в дне {duplicate.Key.Day} указано несколько раз.",
                "Проверка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        ScheduleName = name;
        CycleDays = cycle;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void RefreshGrid()
    {
        var selected = _grid.SelectedRows.Count > 0
            ? _grid.SelectedRows[0].Tag as ScheduledFeeding
            : null;

        _feedings.Sort((left, right) =>
        {
            var day = left.Day.CompareTo(right.Day);
            return day != 0 ? day : left.Time.CompareTo(right.Time);
        });

        _grid.SuspendLayout();
        _grid.Rows.Clear();
        foreach (var feeding in _feedings)
        {
            var index = _grid.Rows.Add(
                feeding.Day,
                feeding.Time.ToString("HH:mm"),
                feeding.Portions,
                feeding.TargetGrams.ToString("0.###"));
            _grid.Rows[index].Tag = feeding;
        }

        _grid.ResumeLayout();

        if (_feedings.Count == 0)
        {
            return;
        }

        var selectIndex = selected is null ? 0 : _feedings.IndexOf(selected);
        _grid.Rows[Math.Clamp(selectIndex, 0, _grid.Rows.Count - 1)].Selected = true;
    }
}

public sealed class FeedingEntryForm : Form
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
            Maximum = Math.Max(10_000, existing?.Portions ?? 1),
            Value = existing?.Portions ?? 1,
            Width = 110
        };
        layout.Controls.Add(_portionsBox, 1, 2);

        AddRowLabel(layout, 3, "Масса для шнека, г:");
        _targetBox = new NumericUpDown
        {
            Minimum = Math.Min(0.1m, existing?.TargetGrams ?? 0.1m),
            Maximum = Math.Max(100_000m, existing?.TargetGrams ?? 20m),
            DecimalPlaces = 28,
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
