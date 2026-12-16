using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class AssignScheduleForm : ScalableForm
{
    private readonly CheckedListBox _checkedList;

    public AssignScheduleForm(
        string scheduleName,
        IReadOnlyList<Feeder> feeders,
        IReadOnlyCollection<Guid> preselectedFeederIds,
        IReadOnlyDictionary<Guid, string?> currentSchedules)
    {
        Text = "Назначение расписания";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(520, 430);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        var title = new Label
        {
            Text = $"Расписание «{scheduleName}»",
            Font = new Font("Segoe UI Semibold", 12F),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(title, 0, 0);

        var hint = new Label
        {
            Text = "Снимите отметку для отмены. Отметка заменит другое расписание.",
            ForeColor = Color.FromArgb(100, 110, 120),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(hint, 0, 1);

        _checkedList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            HorizontalScrollbar = true,
            IntegralHeight = false
        };
        foreach (var feeder in feeders)
        {
            currentSchedules.TryGetValue(feeder.Id, out var current);
            var item = new FeederListItem(feeder, current);
            var isChecked = preselectedFeederIds.Contains(feeder.Id);
            _checkedList.Items.Add(item, isChecked);
        }

        layout.Controls.Add(_checkedList, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };
        var okButton = new Button
        {
            Text = "Сохранить",
            Width = 120,
            Height = 32,
            Enabled = feeders.Count > 0
        };
        okButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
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
        layout.Controls.Add(buttons, 0, 3);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        DialogTheme.Apply(this);
    }

    public IReadOnlyList<Guid> SelectedFeederIds => _checkedList.CheckedItems
        .OfType<FeederListItem>()
        .Select(item => item.Feeder.Id)
        .ToList();

    private sealed class FeederListItem
    {
        private readonly string? _current;

        public FeederListItem(Feeder feeder, string? current)
        {
            Feeder = feeder;
            _current = current;
        }

        public Feeder Feeder { get; }

        public override string ToString()
        {
            var labels = Feeder.Labels.Count == 0
                ? "без меток"
                : string.Join(", ", Feeder.Labels);
            return $"{Feeder.Name} — {DisplayNames.FeederTypeName(Feeder.Type)} ({labels}) — расписание: {_current ?? "нет"}";
        }
    }
}
