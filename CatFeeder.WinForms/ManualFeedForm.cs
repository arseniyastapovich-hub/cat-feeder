using CatFeeder.Core.Models;
using CatFeeder.WinForms.Controls;

namespace CatFeeder.WinForms;

public sealed class ManualFeedForm : ScalableForm
{
    private readonly NumericUpDown _amountBox;

    public ManualFeedForm(Feeder feeder)
    {
        Text = "Ручная выдача";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(540, 335);
        bool portioner = feeder.Type == FeederType.Portioner;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 7 };
        foreach (float height in new[] { 36f, 50, 42, 30, 25, 45, 50 })
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        layout.Controls.Add(new Label { Text = $"{feeder.Name} · {DisplayNames.FeederTypeName(feeder.Type)}",
            Font = LapkaTheme.Font(13, true), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var amountRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var minus = new Button { Text = "−", Width = 42, Height = 38 };
        var plus = new Button { Text = "+", Width = 42, Height = 38 };
        _amountBox = new NumericUpDown { Width = 130, DecimalPlaces = portioner ? 0 : 2,
            Minimum = portioner ? 1m : 0.1m, Maximum = 100_000m, Increment = portioner ? 1m : 5m,
            Value = portioner ? 2m : 20m, ThousandsSeparator = true, Font = LapkaTheme.Font(15, true),
            Margin = new Padding(8, 2, 8, 0) };
        minus.Click += (_, _) => _amountBox.Value = Math.Max(_amountBox.Minimum, _amountBox.Value - _amountBox.Increment);
        plus.Click += (_, _) => _amountBox.Value = Math.Min(_amountBox.Maximum, _amountBox.Value + _amountBox.Increment);
        amountRow.Controls.Add(minus); amountRow.Controls.Add(_amountBox); amountRow.Controls.Add(plus);
        amountRow.Controls.Add(new Label { Text = portioner ? "порций" : "граммов", AutoSize = true, Margin = new Padding(8, 10, 0, 0) });
        layout.Controls.Add(amountRow, 0, 1);
        layout.Controls.Add(DialogTheme.Presets(_amountBox, portioner
            ? new (string, decimal)[] { ("1 порция", 1), ("2 порции", 2), ("3 порции", 3), ("5 порций", 5) }
            : new (string, decimal)[] { ("10 г", 10), ("20 г", 20), ("50 г", 50), ("100 г", 100) }), 0, 2);
        var preview = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = LapkaTheme.Text };
        var meter = new FeedLevelMeter { Dock = DockStyle.Fill };
        var warning = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(preview, 0, 3); layout.Controls.Add(meter, 0, 4); layout.Controls.Add(warning, 0, 5);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var ok = new Button { DialogResult = DialogResult.OK, Width = 145, Height = 38 };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Width = 100, Height = 38 };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 6);
        void Update()
        {
            decimal requested = _amountBox.Value * (portioner ? feeder.PortionGrams : 1m);
            decimal actual = Math.Min(requested, feeder.HopperGrams);
            preview.Text = $"В баке {feeder.HopperGrams:0.###} г из {feeder.CapacityGrams:0.###} г";
            meter.SetLevel(feeder.CapacityGrams, feeder.HopperGrams, 0);
            warning.ForeColor = actual < requested ? LapkaTheme.Error : LapkaTheme.Muted;
            warning.Text = actual < requested ? $"Корма недостаточно. Доступно {actual:0.###} г."
                : portioner ? $"{feeder.PortionGrams:0.###} г за порцию · в миске {feeder.BowlGrams:0.###} г"
                : $"Шнек: {feeder.AugerRateGramsPerSecond:0.###} г/с · в миске {feeder.BowlGrams:0.###} г";
            ok.Text = $"Выдать {actual:0.###} г";
            ok.Enabled = actual > 0;
        }
        _amountBox.ValueChanged += (_, _) => Update();
        Controls.Add(layout); AcceptButton = ok; CancelButton = cancel;
        DialogTheme.Apply(this); Update();
    }

    public decimal Amount => _amountBox.Value;
}
