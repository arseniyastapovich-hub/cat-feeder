using CatFeeder.Core.Models;
using CatFeeder.WinForms.Controls;

namespace CatFeeder.WinForms;

public sealed class ReplenishForm : ScalableForm
{
    private readonly NumericUpDown _amountBox;

    public ReplenishForm(Feeder feeder)
    {
        Text = "Пополнение бака";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(540, 310);
        decimal free = Math.Max(0, feeder.CapacityGrams - feeder.HopperGrams);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 8 };
        foreach (float height in new[] { 36f, 30, 25, 30, 38, 42, 34, 48 })
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        layout.Controls.Add(new Label { Text = feeder.Name, Font = LapkaTheme.Font(13, true),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        layout.Controls.Add(new Label { Text = $"В баке {feeder.HopperGrams:0.###} г из {feeder.CapacityGrams:0.###} г",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        var meter = new FeedLevelMeter { Dock = DockStyle.Fill };
        layout.Controls.Add(meter, 0, 2);
        layout.Controls.Add(new Label { Text = "Зелёный · текущий запас     Медовый · добавляемый корм",
            ForeColor = LapkaTheme.Muted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        _amountBox = new NumericUpDown { Width = 145, DecimalPlaces = 3, Minimum = Math.Min(0.001m, free),
            Maximum = free, Increment = 10, Value = Math.Min(100m, free), ThousandsSeparator = true, Enabled = free > 0 };
        var presets = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var presetButtons = new List<Button>();
        foreach (int percent in new[] { 25, 50, 75, 100 })
        {
            decimal amount = feeder.CapacityGrams * percent / 100m - feeder.HopperGrams;
            var button = new Button { Text = $"До {percent}%", Width = 104, Height = 34, Enabled = amount > 0 && amount <= free };
            button.Click += (_, _) => _amountBox.Value = Math.Clamp(amount, _amountBox.Minimum, _amountBox.Maximum);
            presets.Controls.Add(button); presetButtons.Add(button);
        }
        layout.Controls.Add(presets, 0, 4);
        var amountRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        amountRow.Controls.Add(new Label { Text = "Добавить, г", Width = 118, Height = 36, TextAlign = ContentAlignment.MiddleLeft });
        amountRow.Controls.Add(_amountBox); layout.Controls.Add(amountRow, 0, 5);
        var preview = new Label { Dock = DockStyle.Fill, Font = LapkaTheme.Font(11, true), TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(preview, 0, 6);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var ok = new Button { Text = "Пополнить", DialogResult = DialogResult.OK, Width = 120, Height = 38, Enabled = free > 0 };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Width = 100, Height = 38 };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel); layout.Controls.Add(buttons, 0, 7);
        void Update()
        {
            decimal total = feeder.HopperGrams + _amountBox.Value;
            decimal percentage = feeder.CapacityGrams > 0 ? total / feeder.CapacityGrams * 100 : 0;
            meter.SetLevel(feeder.CapacityGrams, feeder.HopperGrams, _amountBox.Value);
            preview.Text = free <= 0 ? "Бак уже заполнен." : $"После пополнения: {total:0.###} г · {percentage:0.#}%";
            for (int i = 0; i < presetButtons.Count; i++)
            {
                int percent = new[] { 25, 50, 75, 100 }[i];
                LapkaTheme.StyleButton(presetButtons[i], total == feeder.CapacityGrams * percent / 100m);
            }
        }
        _amountBox.ValueChanged += (_, _) => Update();
        Controls.Add(layout); AcceptButton = ok; CancelButton = cancel;
        DialogTheme.Apply(this); Update();
    }

    public decimal Grams => _amountBox.Value;
}
