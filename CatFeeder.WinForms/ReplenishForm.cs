using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class ReplenishForm : Form
{
    private readonly NumericUpDown _amountBox;

    public ReplenishForm(Feeder feeder)
    {
        Text = "Пополнение бака";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 190);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var free = Math.Max(0m, feeder.CapacityGrams - feeder.HopperGrams);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var title = new Label
        {
            Text = feeder.Name,
            Font = new Font("Segoe UI Semibold", 13F),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        layout.Controls.Add(
            new Label
            {
                Text = $"Сейчас в баке: {feeder.HopperGrams:0.###} из {feeder.CapacityGrams:0.###} г",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            1);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 1)!, 2);

        layout.Controls.Add(
            new Label
            {
                Text = "Добавить корма, г:",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            2);

        _amountBox = new NumericUpDown
        {
            Dock = DockStyle.Left,
            Width = 140,
            DecimalPlaces = 1,
            Minimum = free > 0m ? 0.1m : 0m,
            Maximum = Math.Max(0m, free),
            Increment = 10m,
            Value = Math.Max(0m, Math.Min(100m, free)),
            ThousandsSeparator = true,
            Enabled = free > 0m
        };
        layout.Controls.Add(_amountBox, 1, 2);

        layout.Controls.Add(
            new Label
            {
                Text = free > 0m
                    ? $"Свободно в баке: {free:0.###} г."
                    : "Бак уже заполнен до ёмкости.",
                ForeColor = Color.FromArgb(100, 110, 120),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            3);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 3)!, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        var okButton = new Button
        {
            Text = "Пополнить",
            DialogResult = DialogResult.OK,
            Width = 110,
            Height = 32,
            Enabled = free > 0m
        };
        var cancelButton = new Button
        {
            Text = "Отмена",
            DialogResult = DialogResult.Cancel,
            Width = 100,
            Height = 32
        };
        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    public decimal Grams => _amountBox.Value;
}
