namespace CatFeeder.WinForms;

public sealed class LabelsForm : ScalableForm
{
    private readonly ListBox _listBox;
    private readonly TextBox _textBox;
    private readonly List<string> _labels;

    public LabelsForm(IEnumerable<string> labels)
    {
        _labels = labels.ToList();

        Text = "Метки кормушки";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(450, 360);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        var title = new Label
        {
            Text = "Метки помогают подписать устройство. Количество не ограничено.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        _listBox = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false
        };
        layout.Controls.Add(_listBox, 0, 1);
        layout.SetColumnSpan(_listBox, 2);

        _textBox = new TextBox
        {
            Dock = DockStyle.Fill,
            MaxLength = 40,
            Margin = new Padding(0, 6, 8, 4)
        };
        _textBox.KeyDown += TextBox_KeyDown;
        layout.Controls.Add(_textBox, 0, 2);

        var addButton = new Button
        {
            Text = "Добавить",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 4)
        };
        addButton.Click += (_, _) => AddLabel();
        layout.Controls.Add(addButton, 1, 2);

        var actions = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 4) };
        var removeButton = new Button
        {
            Text = "Удалить",
            Width = 100,
            Height = 32
        };
        removeButton.Click += RemoveButton_Click;
        removeButton.Dock = DockStyle.Left;
        removeButton.Margin = new Padding(0, 4, 4, 4);
        actions.Controls.Add(removeButton);

        var okButton = new Button
        {
            Text = "Сохранить",
            DialogResult = DialogResult.OK,
            Width = 110,
            Height = 32
        };
        var cancelButton = new Button
        {
            Text = "Отмена",
            DialogResult = DialogResult.Cancel,
            Width = 100,
            Height = 32
        };
        var confirmation = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 228,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        confirmation.Controls.Add(cancelButton);
        confirmation.Controls.Add(okButton);
        actions.Controls.Add(confirmation);
        layout.Controls.Add(actions, 0, 3);
        layout.SetColumnSpan(actions, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        DialogTheme.Apply(this);
        RefreshList();
    }

    public IReadOnlyList<string> Labels => _labels;

    private void TextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter)
        {
            return;
        }

        AddLabel();
        e.SuppressKeyPress = true;
    }

    private void AddLabel()
    {
        var label = _textBox.Text.Trim();
        if (label.Length == 0)
        {
            return;
        }

        if (label.Length > 40)
        {
            MessageBox.Show(this, "Метка не может быть длиннее 40 символов.", "Метки");
            return;
        }

        if (_labels.Any(existing => string.Equals(existing, label, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "Такая метка уже добавлена.", "Метки");
            return;
        }

        _labels.Add(label);
        _textBox.Clear();
        RefreshList();
    }

    private void RemoveButton_Click(object? sender, EventArgs e)
    {
        if (_listBox.SelectedIndex < 0)
        {
            return;
        }

        _labels.RemoveAt(_listBox.SelectedIndex);
        RefreshList();
    }

    private void RefreshList()
    {
        _listBox.BeginUpdate();
        _listBox.Items.Clear();
        foreach (var label in _labels)
        {
            _listBox.Items.Add(label);
        }

        _listBox.EndUpdate();
    }
}
