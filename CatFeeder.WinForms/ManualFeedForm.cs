using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class ManualFeedForm : Form
{
    private readonly NumericUpDown _amountBox;

    public ManualFeedForm(Feeder feeder)
    {
        Text = "Ручная выдача корма";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(480, 250);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 7
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var i = 0; i < 7; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, i == 6 ? 50F : 28F));
        }

        var title = new Label
        {
            Text = feeder.Name,
            Font = new Font("Segoe UI Semibold", 13F),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        AddInfo(layout, 1, "Тип:", DisplayNames.FeederTypeName(feeder.Type));
        AddInfo(layout, 2, "В баке:", $"{feeder.HopperGrams:0.###} / {feeder.CapacityGrams:0.###} г");
        AddInfo(layout, 3, "В миске:", $"{feeder.BowlGrams:0.###} г");

        var isPortioner = feeder.Type == FeederType.Portioner;
        var label = new Label
        {
            Text = isPortioner ? "Количество порций:" : "Целевая масса, г:",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(label, 0, 4);

        _amountBox = new NumericUpDown
        {
            Dock = DockStyle.Left,
            Width = 140,
            DecimalPlaces = isPortioner ? 0 : 2,
            Minimum = isPortioner ? 1m : 0.1m,
            Maximum = 100_000m,
            Increment = isPortioner ? 1m : 5m,
            Value = isPortioner ? 2m : 20m,
            ThousandsSeparator = true
        };
        layout.Controls.Add(_amountBox, 1, 4);

        AddInfo(
            layout,
            5,
            "Механизм:",
            isPortioner
                ? $"{feeder.PortionGrams:0.###} г за порцию"
                : $"{feeder.AugerRateGramsPerSecond:0.###} г/с, цель по весам");

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var okButton = new Button
        {
            Text = "Выдать",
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
        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    public decimal Amount => _amountBox.Value;

    private static void AddInfo(TableLayoutPanel layout, int row, string caption, string value)
    {
        layout.Controls.Add(
            new Label
            {
                Text = caption,
                ForeColor = Color.FromArgb(100, 110, 120),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            row);

        layout.Controls.Add(
            new Label
            {
                Text = value,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            1,
            row);
    }
}
