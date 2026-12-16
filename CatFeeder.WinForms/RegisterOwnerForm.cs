namespace CatFeeder.WinForms;

public sealed class RegisterOwnerForm : ScalableForm
{
    private readonly TextBox _loginBox;
    private readonly TextBox _nameBox;
    private readonly TextBox _passwordBox;
    private readonly TextBox _confirmBox;

    public RegisterOwnerForm()
    {
        Text = "Регистрация владельца";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(490, 340);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 7
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 16F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        AddRowLabel(layout, 0, "Логин:");
        _loginBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 30, Margin = new Padding(0, 5, 0, 5) };
        layout.Controls.Add(_loginBox, 1, 0);

        AddRowLabel(layout, 1, "Имя владельца:");
        _nameBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 80, Margin = new Padding(0, 5, 0, 5) };
        layout.Controls.Add(_nameBox, 1, 1);

        AddRowLabel(layout, 2, "Пароль:");
        _passwordBox = new TextBox
        {
            Dock = DockStyle.Fill,
            MaxLength = 128,
            UseSystemPasswordChar = true,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_passwordBox, 1, 2);

        AddRowLabel(layout, 3, "Повтор пароля:");
        _confirmBox = new TextBox
        {
            Dock = DockStyle.Fill,
            MaxLength = 128,
            UseSystemPasswordChar = true,
            Margin = new Padding(0, 5, 0, 5)
        };
        layout.Controls.Add(_confirmBox, 1, 3);

        var hint = new Label
        {
            Text = "Пароль должен содержать не менее 4 символов.",
            ForeColor = Color.FromArgb(100, 110, 120),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(hint, 0, 5);
        layout.SetColumnSpan(hint, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var okButton = new Button
        {
            Text = "Зарегистрировать",
            Width = 175,
            Height = 32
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
        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
        DialogTheme.Apply(this);
    }

    public string Login { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public string Password { get; private set; } = string.Empty;

    private void ValidateAndClose()
    {
        if (_loginBox.Text.Trim().Length == 0 || _nameBox.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Заполните логин и имя владельца.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_passwordBox.Text.Length < 4)
        {
            MessageBox.Show(this, "Пароль должен содержать не менее 4 символов.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_passwordBox.Text != _confirmBox.Text)
        {
            MessageBox.Show(this, "Пароли не совпадают.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Login = _loginBox.Text.Trim();
        DisplayName = _nameBox.Text.Trim();
        Password = _passwordBox.Text;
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
}
