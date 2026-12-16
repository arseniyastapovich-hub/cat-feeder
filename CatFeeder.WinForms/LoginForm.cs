using CatFeeder.Core.Models;


namespace CatFeeder.WinForms;

public sealed class LoginForm : ScalableForm
{
    private readonly AppController _controller;
    private readonly TextBox _loginBox, _passwordBox;
    private readonly Label _error;

    public LoginForm(AppController controller)
    {
        _controller = controller;
        Text = "Лапка — вход";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true; MinimizeBox = false;
        ClientSize = new Size(1000, 620); MinimumSize = new Size(440, 540);
        BackColor = LapkaTheme.Surface;
        Font = LapkaTheme.Font(11);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var art = new Panel { Dock = DockStyle.Fill, BackColor = LapkaTheme.Peach, Padding = new Padding(28) };
        var brand = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = art.BackColor };
        var mark = new Panel { Dock = DockStyle.Left, Width = 60, BackColor = art.BackColor };
        mark.Paint += (_, e) => { float s = mark.DeviceDpi / 96f; BrandArtwork.DrawMark(e.Graphics, new RectangleF(0, 4*s, 52*s, 52*s)); };
        brand.Controls.Add(new Label { Text = "Лапка", Font = LapkaTheme.Font(27, true), ForeColor = LapkaTheme.Text,
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });
        brand.Controls.Add(mark);
        var caption = new Label { Text = "Кормушка для кота", Font = LapkaTheme.Font(11), ForeColor = LapkaTheme.Muted,
            Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleLeft };
        var scene = new LoginArtwork { Dock = DockStyle.Fill };
        art.Controls.Add(scene); art.Controls.Add(brand); art.Controls.Add(caption);
        root.Controls.Add(art, 0, 0);

        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 11,
            Padding = new Padding(42, 44, 42, 24), BackColor = LapkaTheme.Surface };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (float h in new[] { 48, 42, 25, 45, 25, 45, 30, 30, 48, 36, 36 })
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        form.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.Controls.Add(new Label { Text = "Вход в Лапку", Font = LapkaTheme.Font(25, true),
            ForeColor = LapkaTheme.Text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        form.Controls.Add(new Label { Text = "Войдите в свою учётную запись", Font = LapkaTheme.Font(11),
            ForeColor = LapkaTheme.Muted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        form.Controls.Add(Caption("Логин"), 0, 2);
        _loginBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 30, BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 4, 0, 8), TabIndex = 0, BackColor = LapkaTheme.Background, ForeColor = LapkaTheme.Text };
        form.Controls.Add(_loginBox, 0, 3);
        form.Controls.Add(Caption("Пароль"), 0, 4);
        _passwordBox = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true, MaxLength = 128,
            BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 0, 8), TabIndex = 1,
            BackColor = LapkaTheme.Background, ForeColor = LapkaTheme.Text };
        form.Controls.Add(_passwordBox, 0, 5);
        var show = new CheckBox { Text = "Показать пароль", AutoSize = true, ForeColor = LapkaTheme.Muted, TabIndex = 2 };
        show.CheckedChanged += (_, _) => _passwordBox.UseSystemPasswordChar = !show.Checked;
        form.Controls.Add(show, 0, 6);
        _error = new Label { ForeColor = LapkaTheme.Error, Dock = DockStyle.Fill, AutoEllipsis = true };
        form.Controls.Add(_error, 0, 7);
        var login = new Button { Text = "Войти", Dock = DockStyle.Fill, TabIndex = 3, Margin = new Padding(0, 0, 0, 4) };
        LapkaTheme.StyleButton(login, true); login.Click += LoginButton_Click;
        form.Controls.Add(login, 0, 8);
        form.Controls.Add(new Label { Text = "Демонстрационные аккаунты", Font = LapkaTheme.Font(11, true),
            ForeColor = LapkaTheme.Text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 9);
        var demo = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
        foreach (var account in new[] { ("Администратор", "admin", "admin123"), ("Анна", "anna", "anna123"), ("Борис", "boris", "boris123") })
        {
            var fill = new Button { Text = account.Item1, Width = account.Item2 == "admin" ? 140 : 76, Height = 36, TabStop = false };
            LapkaTheme.StyleButton(fill);
            fill.Click += (_, _) => { _loginBox.Text = account.Item2; _passwordBox.Text = account.Item3; _error.Text = ""; };
            demo.Controls.Add(fill);
        }
        if (!Program.IsDemoSession)
        {
            var separate = new Button { Text = "Отдельный деморежим", Width = 205, Height = 36 };
            LapkaTheme.StyleButton(separate); separate.Click += (_, _) => AppController.OpenDemoWindow(this); demo.Controls.Add(separate);
        }
        form.RowStyles[10].Height = 76;
        form.Controls.Add(demo, 0, 10); root.Controls.Add(form, 1, 0); Controls.Add(root);
        AcceptButton = login; Shown += (_, _) => _loginBox.Focus();
        void AdaptArtwork()
        {
            bool narrow = ClientSize.Width * 96f / DeviceDpi < 760;
            art.Visible = !narrow;
            root.ColumnStyles[0].Width = narrow ? 0 : 51;
            root.ColumnStyles[1].Width = narrow ? 100 : 49;
            int side = narrow ? 24 : 42;
            form.Padding = new Padding(side, 30, side, 20);
        }
        ClientSizeChanged += (_, _) => AdaptArtwork();
        Shown += (_, _) => AdaptArtwork();
    }

    private static Label Caption(string text) => new() { Text = text, Dock = DockStyle.Fill,
        ForeColor = LapkaTheme.Text, Font = LapkaTheme.Font(10, true), TextAlign = ContentAlignment.BottomLeft };

    public User? AuthenticatedUser { get; private set; }
    private void LoginButton_Click(object? sender, EventArgs e)
    {
        var result = _controller.System.Accounts.Login(_loginBox.Text, _passwordBox.Text);
        _controller.SaveOrShow(this);
        if (!result.Success || result.User is null)
        {
            _error.Text = result.Message; _passwordBox.Clear(); _passwordBox.Focus(); return;
        }
        AuthenticatedUser = result.User; DialogResult = DialogResult.OK; Close();
    }
}
