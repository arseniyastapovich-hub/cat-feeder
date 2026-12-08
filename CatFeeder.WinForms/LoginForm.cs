using CatFeeder.Core.Models;

namespace CatFeeder.WinForms;

public sealed class LoginForm : Form
{
    private readonly AppController _controller;
    private readonly TextBox _loginBox;
    private readonly TextBox _passwordBox;

    public LoginForm(AppController controller)
    {
        _controller = controller;

        Text = "Кормушка для кота — вход";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(500, 340);
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Font;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(26, 20, 26, 18),
            ColumnCount = 2,
            RowCount = 8
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 16F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var title = new Label
        {
            Text = "Кормушка для кота",
            Font = new Font("Segoe UI Semibold", 18F),
            ForeColor = Color.FromArgb(33, 47, 61),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        var subtitle = new Label
        {
            Text = "Учебный прототип. Вход по логину и паролю.",
            ForeColor = Color.FromArgb(100, 110, 120),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft
        };
        layout.Controls.Add(subtitle, 0, 1);
        layout.SetColumnSpan(subtitle, 2);

        layout.Controls.Add(CreateFieldLabel("Логин:"), 0, 2);
        _loginBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 2),
            MaxLength = 30
        };
        layout.Controls.Add(_loginBox, 1, 2);

        layout.Controls.Add(CreateFieldLabel("Пароль:"), 0, 3);
        _passwordBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 2),
            UseSystemPasswordChar = true,
            MaxLength = 128
        };
        layout.Controls.Add(_passwordBox, 1, 3);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };

        var loginButton = new Button
        {
            Text = "Войти",
            Width = 120,
            Height = 32,
            BackColor = Color.FromArgb(45, 108, 223),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        loginButton.FlatAppearance.BorderSize = 0;
        loginButton.Click += LoginButton_Click;

        var exitButton = new Button
        {
            Text = "Выход",
            Width = 100,
            Height = 32,
            DialogResult = DialogResult.Cancel
        };

        buttons.Controls.Add(loginButton);
        buttons.Controls.Add(exitButton);
        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 2);

        var hint = new Label
        {
            Text = "Демо-доступ:\n" +
                   "admin / admin123 — администратор\n" +
                   "anna / anna123, boris / boris123 — владельцы",
            ForeColor = Color.FromArgb(110, 118, 126),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft
        };
        layout.Controls.Add(hint, 0, 7);
        layout.SetColumnSpan(hint, 2);

        Controls.Add(layout);
        AcceptButton = loginButton;
        CancelButton = exitButton;
        Shown += (_, _) => _loginBox.Focus();
    }

    public User? AuthenticatedUser { get; private set; }

    private static Label CreateFieldLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private void LoginButton_Click(object? sender, EventArgs e)
    {
        var result = _controller.System.Accounts.Login(_loginBox.Text, _passwordBox.Text);
        _controller.SaveOrShow(this);

        if (!result.Success || result.User is null)
        {
            MessageBox.Show(
                this,
                result.Message,
                "Вход не выполнен",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _passwordBox.Clear();
            _passwordBox.Focus();
            return;
        }

        AuthenticatedUser = result.User;
        DialogResult = DialogResult.OK;
        Close();
    }
}
