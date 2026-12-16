using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class AddFeederForm : ScalableForm
{
    private readonly ComboBox _ownerBox;
    private readonly TextBox _nameBox;
    private readonly ComboBox _typeBox;
    private readonly NumericUpDown _capacityBox;
    private readonly NumericUpDown _hopperBox;
    private readonly NumericUpDown _portionBox;
    private readonly NumericUpDown _rateBox;

    public AddFeederForm(IReadOnlyList<User> owners)
    {
        Text = "Добавление кормушки";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(520, 410);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 9
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var i = 0; i < 8; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        }

        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        AddRowLabel(layout, 0, "Владелец:");
        _ownerBox = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 5, 0, 5)
        };
        foreach (var owner in owners)
        {
            _ownerBox.Items.Add(new OwnerItem(owner));
        }

        if (_ownerBox.Items.Count > 0)
        {
            _ownerBox.SelectedIndex = 0;
        }

        layout.Controls.Add(_ownerBox, 1, 0);

        AddRowLabel(layout, 1, "Название:");
        _nameBox = new TextBox
        {
            Dock = DockStyle.Fill,
            MaxLength = 80,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_nameBox, 1, 1);

        AddRowLabel(layout, 2, "Тип кормушки:");
        _typeBox = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 5, 0, 5)
        };
        _typeBox.Items.Add("Дозатор");
        _typeBox.Items.Add("Шнек и весы");
        _typeBox.SelectedIndex = 0;
        _typeBox.SelectedIndexChanged += (_, _) => UpdateMechanismFields();
        layout.Controls.Add(_typeBox, 1, 2);

        AddRowLabel(layout, 3, "Ёмкость бака, г:");
        _capacityBox = new NumericUpDown
        {
            Width = 140,
            Minimum = 1m,
            Maximum = 100_000m,
            DecimalPlaces = 0,
            Increment = 100m,
            Value = 1000m,
            ThousandsSeparator = true,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_capacityBox, 1, 3);

        AddRowLabel(layout, 4, "Начальный запас, г:");
        _hopperBox = new NumericUpDown
        {
            Width = 140,
            Minimum = 0m,
            Maximum = 1000m,
            DecimalPlaces = 0,
            Increment = 100m,
            Value = 0m,
            ThousandsSeparator = true,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_hopperBox, 1, 4);

        _capacityBox.ValueChanged += (_, _) =>
        {
            _hopperBox.Maximum = _capacityBox.Value;
            if (_hopperBox.Value > _hopperBox.Maximum)
            {
                _hopperBox.Value = _hopperBox.Maximum;
            }
        };

        AddRowLabel(layout, 5, "Масса порции, г:");
        _portionBox = new NumericUpDown
        {
            Width = 140,
            Minimum = 0.1m,
            Maximum = 10_000m,
            DecimalPlaces = 2,
            Increment = 1m,
            Value = 10m,
            ThousandsSeparator = true,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_portionBox, 1, 5);

        AddRowLabel(layout, 6, "Скорость шнека, г/с:");
        _rateBox = new NumericUpDown
        {
            Width = 140,
            Minimum = 0.1m,
            Maximum = 1000m,
            DecimalPlaces = 2,
            Increment = 1m,
            Value = 2m,
            ThousandsSeparator = true,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_rateBox, 1, 6);

        var hint = new Label
        {
            Text = "Метки и пополнение бака позже настраивает владелец.",
            ForeColor = Color.FromArgb(100, 110, 120),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(hint, 0, 7);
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
            Text = "Добавить",
            Width = 110,
            Height = 32,
            Enabled = owners.Count > 0
        };
        okButton.Click += (_, _) => ValidateAndClose();
        var cancelButton = new Button
        {
            Text = "Отмена",
            DialogResult = DialogResult.Cancel,
            Width = 100,
            Height = 32
        };
        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 8);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        DialogTheme.Apply(this);
        UpdateMechanismFields();
    }

    public Guid OwnerId { get; private set; }

    public string FeederName { get; private set; } = string.Empty;

    public FeederType FeederType { get; private set; }

    public decimal CapacityGrams { get; private set; }

    public decimal InitialHopperGrams { get; private set; }

    public decimal PortionGrams { get; private set; }

    public decimal AugerRateGramsPerSecond { get; private set; }

    private void UpdateMechanismFields()
    {
        var isPortioner = _typeBox.SelectedIndex == 0;
        _portionBox.Enabled = isPortioner;
        _rateBox.Enabled = !isPortioner;
    }

    private void ValidateAndClose()
    {
        if (_ownerBox.SelectedItem is not OwnerItem owner)
        {
            MessageBox.Show(this, "Выберите владельца.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_nameBox.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Введите название кормушки.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        OwnerId = owner.User.Id;
        FeederName = _nameBox.Text.Trim();
        FeederType = _typeBox.SelectedIndex == 0 ? FeederType.Portioner : FeederType.Auger;
        CapacityGrams = _capacityBox.Value;
        InitialHopperGrams = _hopperBox.Value;
        PortionGrams = _portionBox.Value;
        AugerRateGramsPerSecond = _rateBox.Value;
        DialogResult = DialogResult.OK;
        Close();
    }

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

    private sealed class OwnerItem
    {
        public OwnerItem(User user)
        {
            User = user;
        }

        public User User { get; }

        public override string ToString()
        {
            return $"{User.DisplayName} ({User.Login})";
        }
    }
}
