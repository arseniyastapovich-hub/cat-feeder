namespace CatFeeder.WinForms;

internal static class DialogTheme
{
    internal static void Apply(Form form)
    {
        form.BackColor = LapkaTheme.Surface;
        form.ForeColor = LapkaTheme.Text;
        form.Font = LapkaTheme.Font(10);
        StyleChildren(form, form.AcceptButton as Button);
        var heading = new DialogHeading(form.Text) { Dock = DockStyle.Top, Height = 58 };
        form.ClientSize = new Size(form.ClientSize.Width, form.ClientSize.Height + heading.Height);
        if (form.MinimumSize != Size.Empty)
            form.MinimumSize = new Size(form.MinimumSize.Width, form.MinimumSize.Height + heading.Height);
        form.Controls.Add(heading);
    }

    private sealed class DialogHeading : Panel
    {
        internal DialogHeading(string title)
        {
            BackColor = LapkaTheme.Background;
            var label = new Label
            {
                Text = title, Font = LapkaTheme.Font(16, true), ForeColor = LapkaTheme.Text,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(60, 0, 12, 0)
            };
            Controls.Add(label);
            label.Paint += (_, e) =>
            {
                float s = DeviceDpi / 96f;
                BrandArtwork.DrawMark(e.Graphics, new RectangleF(8 * s, 13 * s, 46 * s, 26 * s));
                using var line = new Pen(LapkaTheme.Border);
                e.Graphics.DrawLine(line, 0, label.Height - 1, label.Width, label.Height - 1);
            };
        }
    }

    private static void StyleChildren(Control parent, Button? primary)
    {
        foreach (Control control in parent.Controls)
        {
            switch (control)
            {
                case Button button:
                    LapkaTheme.StyleButton(button, button == primary);
                    break;
                case Label label:
                    label.ForeColor = label.Font.Size >= 12 ? LapkaTheme.Text : 
                        label.ForeColor == SystemColors.ControlText ? LapkaTheme.Text : LapkaTheme.Muted;
                    break;
                case DataGridView grid:
                    grid.BackgroundColor = LapkaTheme.Surface;
                    grid.BorderStyle = BorderStyle.None;
                    grid.EnableHeadersVisualStyles = false;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = LapkaTheme.AccentLight;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = LapkaTheme.AccentDark;
                    grid.DefaultCellStyle.BackColor = LapkaTheme.Surface;
                    grid.DefaultCellStyle.ForeColor = LapkaTheme.Text;
                    grid.DefaultCellStyle.SelectionBackColor = LapkaTheme.AccentLight;
                    grid.DefaultCellStyle.SelectionForeColor = LapkaTheme.AccentDark;
                    grid.GridColor = LapkaTheme.Border;
                    grid.RowTemplate.Height = 32;
                    break;
                case TextBoxBase box:
                    box.BackColor = LapkaTheme.Surface;
                    box.ForeColor = LapkaTheme.Text;
                    break;
                case NumericUpDown number:
                    number.BackColor = LapkaTheme.Surface;
                    number.ForeColor = LapkaTheme.Text;
                    break;
                case ListBox list:
                    list.BackColor = LapkaTheme.Background;
                    list.ForeColor = LapkaTheme.Text;
                    break;
                case ComboBox combo:
                    combo.BackColor = LapkaTheme.Background;
                    combo.ForeColor = LapkaTheme.Text;
                    break;
            }
            if (control.HasChildren) StyleChildren(control, primary);
        }
    }

    internal static FlowLayoutPanel Presets(NumericUpDown amount, IEnumerable<(string Text, decimal Value)> values)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        foreach (var (text, value) in values)
        {
            var button = new Button { Text = text, Width = 108, Height = 30, Enabled = value > 0 && value >= amount.Minimum && value <= amount.Maximum };
            button.Click += (_, _) => amount.Value = value;
            LapkaTheme.StyleButton(button);
            button.Padding = Padding.Empty;
            panel.Controls.Add(button);
        }
        return panel;
    }
}

