using System.Diagnostics;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;

namespace CatFeeder.WinForms;

public sealed class MainForm : Form
{
    private readonly AppController _controller;
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly bool _isAdmin;
    private readonly System.Windows.Forms.Timer _simulationTimer;
    private readonly System.Windows.Forms.Timer _autoSaveTimer;
    private readonly Stopwatch _clock = new();

    private Label _userValueLabel = null!;
    private Label _timeValueLabel = null!;
    private Label _speedValueLabel = null!;
    private ToolStripStatusLabel _usersStatus = null!;
    private ToolStripStatusLabel _feedersStatus = null!;
    private ToolStripStatusLabel _massStatus = null!;

    private TabControl _tabs = null!;
    private TabPage _feedersPage = null!;
    private TabPage _schedulesPage = null!;
    private TabPage _journalPage = null!;
    private TabPage? _adminPage;

    private BufferedDataGridView _feederGrid = null!;
    private BufferedDataGridView _scheduleGrid = null!;
    private BufferedDataGridView _journalGrid = null!;
    private ProgressBar _hopperProgress = null!;
    private Label _feederDetails = null!;
    private ComboBox _journalFeederFilter = null!;
    private ComboBox _journalActionFilter = null!;
    private BufferedDataGridView? _usersGrid;

    private Button _feedButton = null!;
    private Button _replenishButton = null!;
    private Button _labelsButton = null!;
    private Button _newScheduleButton = null!;
    private Button _editScheduleButton = null!;
    private Button _assignScheduleButton = null!;

    private ComboBox? _speedCombo;
    private bool _loadingSpeed;
    private bool _logoutRequested;
    private bool _simulationPaused;
    private int _tickCounter;

    public MainForm(AppController controller, User user)
    {
        _controller = controller;
        _system = controller.System;
        _user = user;
        _isAdmin = user.Role == UserRole.Administrator;

        Text = "Кормушка для кота";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1200, 760);
        MinimumSize = new Size(980, 620);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.FromArgb(248, 249, 251);
        AutoScaleMode = AutoScaleMode.Font;

        _simulationTimer = new System.Windows.Forms.Timer { Interval = 100 };
        _simulationTimer.Tick += SimulationTimer_Tick;
        _autoSaveTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _autoSaveTimer.Tick += (_, _) => _controller.SaveOrShow(this, quiet: true);

        BuildUi();
        Shown += MainForm_Shown;
        FormClosing += MainForm_FormClosing;
        FormClosed += (_, _) =>
        {
            _simulationTimer.Dispose();
            _autoSaveTimer.Dispose();
        };
    }

    public bool LogoutRequested => _logoutRequested;

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));

        var header = BuildHeader();
        header.Dock = DockStyle.Fill;
        root.Controls.Add(header, 0, 0);

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(14, 6)
        };
        _feedersPage = new TabPage("Кормушки") { BackColor = Color.White };
        _schedulesPage = new TabPage("Расписания") { BackColor = Color.White };
        _journalPage = new TabPage("Журнал") { BackColor = Color.White };
        _tabs.TabPages.Add(_feedersPage);
        _tabs.TabPages.Add(_schedulesPage);
        _tabs.TabPages.Add(_journalPage);

        BuildFeederPage();
        BuildSchedulePage();
        BuildJournalPage();

        if (_isAdmin)
        {
            _adminPage = new TabPage("Администрирование") { BackColor = Color.White };
            _tabs.TabPages.Add(_adminPage);
            BuildAdminPage();
        }

        _tabs.SelectedIndexChanged += (_, _) => RefreshCurrentTab();
        root.Controls.Add(_tabs, 0, 1);

        var statusStrip = new StatusStrip
        {
            Dock = DockStyle.Fill,
            SizingGrip = false,
            AutoSize = false,
            Height = 26,
            BackColor = Color.FromArgb(238, 241, 245)
        };
        _usersStatus = new ToolStripStatusLabel();
        _feedersStatus = new ToolStripStatusLabel();
        _massStatus = new ToolStripStatusLabel();
        statusStrip.Items.Add(_usersStatus);
        statusStrip.Items.Add(new ToolStripSeparator());
        statusStrip.Items.Add(_feedersStatus);
        statusStrip.Items.Add(new ToolStripSeparator());
        statusStrip.Items.Add(_massStatus);
        root.Controls.Add(statusStrip, 0, 2);

        Controls.Add(root);
    }

    private Control BuildHeader()
    {
        var header = new TableLayoutPanel
        {
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.FromArgb(245, 247, 250),
            Padding = new Padding(16, 8, 16, 8),
            Margin = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));

        _userValueLabel = CreateHeaderValue("Пользователь");
        header.Controls.Add(CreateHeaderBlock("Пользователь", string.Empty, _userValueLabel), 0, 0);
        _timeValueLabel = CreateHeaderValue("Время симуляции");
        header.Controls.Add(CreateHeaderBlock("Время симуляции", string.Empty, _timeValueLabel), 1, 0);
        _speedValueLabel = CreateHeaderValue("Скорость симуляции");
        header.Controls.Add(CreateHeaderBlock("Скорость симуляции", string.Empty, _speedValueLabel), 2, 0);

        var logout = new Button
        {
            Text = "Выйти",
            Width = 100,
            Height = 32,
            Anchor = AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White
        };
        logout.Click += LogoutButton_Click;
        header.Controls.Add(logout, 3, 0);
        return header;
    }

    private static Label CreateHeaderValue(string _)
    {
        return new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 12F),
            ForeColor = Color.FromArgb(33, 47, 61),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseCompatibleTextRendering = false
        };
    }

    private static Control CreateHeaderBlock(string caption, string? value, Label? valueLabel = null)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 18, 0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.Controls.Add(
            new Label
            {
                Text = caption,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(110, 118, 126),
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            0);

        var valueControl = valueLabel ?? new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 12F),
            ForeColor = Color.FromArgb(33, 47, 61),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        valueControl.Dock = DockStyle.Fill;
        layout.Controls.Add(valueControl, 0, 1);
        return layout;
    }

    private void BuildFeederPage()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));

        _feederGrid = CreateGrid();
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Название", FillWeight = 18 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "owner", HeaderText = "Владелец", FillWeight = 11 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "type", HeaderText = "Тип", FillWeight = 11 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "hopper", HeaderText = "Бак, г", FillWeight = 11 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "bowl", HeaderText = "Миска, г", FillWeight = 8 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "labels", HeaderText = "Метки", FillWeight = 15 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "schedule", HeaderText = "Расписание", FillWeight = 20 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "next", HeaderText = "Следующее кормление", FillWeight = 23 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "state", HeaderText = "Состояние", FillWeight = 16 });
        _feederGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "sensors", HeaderText = "Датчики", FillWeight = 15 });
        _feederGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && !_isAdmin)
            {
                FeedButton_Click(null, EventArgs.Empty);
            }
        };
        var feederContent = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, Size = new Size(1000, 500), Panel1MinSize = 400, Panel2MinSize = 220, SplitterDistance = 650 };
        feederContent.Panel1.Controls.Add(_feederGrid);
        var details = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _hopperProgress = new ProgressBar { Dock = DockStyle.Fill, Maximum = 100 };
        _feederDetails = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, Padding = new Padding(0, 12, 0, 0) };
        details.Controls.Add(_hopperProgress, 0, 0);
        details.Controls.Add(_feederDetails, 0, 1);
        feederContent.Panel2.Controls.Add(details);
        _feederGrid.SelectionChanged += (_, _) => RefreshFeederDetails();
        layout.Controls.Add(feederContent, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };

        _feedButton = CreateActionButton("Ручная выдача...", FeedButton_Click);
        _replenishButton = CreateActionButton("Пополнить бак...", ReplenishButton_Click);
        _labelsButton = CreateActionButton("Метки...", LabelsButton_Click);
        var refreshButton = CreateActionButton("Обновить", (_, _) => RefreshAll());

        if (!_isAdmin)
        {
            buttons.Controls.Add(_feedButton);
            buttons.Controls.Add(_replenishButton);
            buttons.Controls.Add(_labelsButton);
            buttons.Controls.Add(CreateActionButton("Отменить расписание", (_, _) =>
            {
                try
                {
                    var feeder = RequireSelectedFeeder();
                    _system.Schedules.UnassignSchedule(_user, feeder.Id);
                    _controller.SaveOrShow(this);
                    RefreshAll();
                }
                catch (DomainException ex)
                {
                    _controller.SaveOrShow(this);
                    MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }));
        }

        buttons.Controls.Add(refreshButton);
        layout.Controls.Add(buttons, 0, 1);

        _feedersPage.Controls.Add(layout);
    }

    private void BuildSchedulePage()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));

        _scheduleGrid = CreateGrid();
        _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Название", FillWeight = 30 });
        _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "cycle", HeaderText = "Цикл", FillWeight = 10 });
        _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "feedings", HeaderText = "Кормления", FillWeight = 40 });
        _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "assigned", HeaderText = "Назначено", FillWeight = 20 });
        layout.Controls.Add(_scheduleGrid, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };

        _newScheduleButton = CreateActionButton("Создать...", NewScheduleButton_Click);
        _editScheduleButton = CreateActionButton("Изменить...", EditScheduleButton_Click);
        _assignScheduleButton = CreateActionButton("Назначить...", AssignScheduleButton_Click);
        var importButton = CreateActionButton("Импорт...", ImportScheduleButton_Click);
        var exportButton = CreateActionButton("Экспорт...", ExportScheduleButton_Click);
        var refreshButton = CreateActionButton("Обновить", (_, _) => RefreshAll());

        if (!_isAdmin)
        {
            buttons.Controls.Add(_newScheduleButton);
            buttons.Controls.Add(_editScheduleButton);
            buttons.Controls.Add(_assignScheduleButton);
        }

        buttons.Controls.Add(importButton);
        buttons.Controls.Add(exportButton);
        buttons.Controls.Add(refreshButton);
        layout.Controls.Add(buttons, 0, 1);

        _schedulesPage.Controls.Add(layout);
    }

    private void BuildJournalPage()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));

        _journalGrid = CreateGrid();
        _journalGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "time", HeaderText = "Время", FillWeight = 16 });
        _journalGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "user", HeaderText = "Пользователь", FillWeight = 13 });
        _journalGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "feeder", HeaderText = "Кормушка", FillWeight = 16 });
        _journalGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "action", HeaderText = "Действие", FillWeight = 15 });
        _journalGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "result", HeaderText = "Результат", FillWeight = 33 });
        _journalGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "mass", HeaderText = "Масса, г", FillWeight = 7 });
        layout.Controls.Add(_journalGrid, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var exportButton = CreateActionButton("Экспорт CSV...", ExportJournalButton_Click);
        var refreshButton = CreateActionButton("Обновить", (_, _) => RefreshAll());
        _journalFeederFilter = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        _journalActionFilter = new ComboBox { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
        _journalFeederFilter.Items.Add("Все кормушки");
        _journalActionFilter.Items.Add("Все действия");
        _journalFeederFilter.SelectedIndex = 0;
        _journalActionFilter.SelectedIndex = 0;
        _journalFeederFilter.SelectedIndexChanged += (_, _) => RefreshJournalGrid();
        _journalActionFilter.SelectedIndexChanged += (_, _) => RefreshJournalGrid();
        buttons.Controls.Add(exportButton);
        buttons.Controls.Add(refreshButton);
        buttons.Controls.Add(_journalFeederFilter);
        buttons.Controls.Add(_journalActionFilter);
        buttons.Controls.Add(CreateActionButton("Сбросить", (_, _) => { _journalFeederFilter.SelectedIndex = 0; _journalActionFilter.SelectedIndex = 0; }));
        layout.Controls.Add(buttons, 0, 1);

        _journalPage.Controls.Add(layout);
    }

    private void BuildAdminPage()
    {
        if (_adminPage is null)
        {
            return;
        }

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));

        layout.Controls.Add(
            new Label
            {
                Text = "Пользователи системы",
                Font = new Font("Segoe UI Semibold", 10F),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            0);

        _usersGrid = CreateGrid();
        _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "login", HeaderText = "Логин", FillWeight = 25 });
        _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Имя", FillWeight = 45 });
        _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "role", HeaderText = "Роль", FillWeight = 30 });
        layout.Controls.Add(_usersGrid, 0, 1);

        var userButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var registerButton = CreateActionButton("Зарегистрировать владельца...", RegisterOwnerButton_Click);
        var addFeederButton = CreateActionButton("Добавить кормушку...", AddFeederButton_Click);
        var refreshButton = CreateActionButton("Обновить", (_, _) => RefreshAll());
        userButtons.Controls.Add(registerButton);
        userButtons.Controls.Add(addFeederButton);
        userButtons.Controls.Add(refreshButton);
        layout.Controls.Add(userButtons, 0, 2);

        var speedPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, 12, 0, 0)
        };
        speedPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145F));
        speedPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390F));
        speedPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        speedPanel.Controls.Add(
            new Label
            {
                Text = "Скорость симуляции:",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            },
            0,
            0);

        _speedCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DisplayMember = nameof(SimulationSpeedOption.Title),
            DataSource = SimulationSpeeds.All.ToList()
        };
        _speedCombo.SelectedIndexChanged += SpeedCombo_SelectedIndexChanged;
        speedPanel.Controls.Add(_speedCombo, 1, 0);
        var pauseButton = CreateActionButton("Пауза", (_, _) =>
        {
            _simulationPaused = !_simulationPaused;
            _clock.Restart();
            _system.Journal.Append(_user, null, LogActions.ChangeSpeed, _simulationPaused ? "Симуляция приостановлена." : "Симуляция продолжена.");
            _controller.SaveOrShow(this);
            ((Button)speedPanel.GetControlFromPosition(2, 0)!).Text = _simulationPaused ? "Продолжить" : "Пауза";
        });
        speedPanel.Controls.Add(pauseButton, 2, 0);
        layout.Controls.Add(speedPanel, 0, 3);

        _adminPage.Controls.Add(layout);
        LoadSpeedCombo();
    }

    private static Button CreateActionButton(string text, EventHandler? onClick = null)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(96, 32),
            Margin = new Padding(0, 0, 8, 0),
            Padding = new Padding(8, 0, 8, 0)
        };

        if (onClick is not null)
        {
            button.Click += onClick;
        }

        return button;
    }

    private static BufferedDataGridView CreateGrid()
    {
        return new BufferedDataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            RowTemplate = { Height = 25 },
            GridColor = Color.FromArgb(226, 230, 235)
        };
    }

    private void MainForm_Shown(object? sender, EventArgs e)
    {
        RefreshAll();
        _clock.Restart();
        _simulationTimer.Start();
        _autoSaveTimer.Start();
    }

    private void SimulationTimer_Tick(object? sender, EventArgs e)
    {
        var elapsed = _clock.Elapsed;
        _clock.Restart();
        if (_simulationPaused) return;
        if (elapsed > TimeSpan.FromSeconds(2))
        {
            elapsed = TimeSpan.FromSeconds(2);
        }

        try
        {
            _system.Simulation.AdvanceRealTime(elapsed);
        }
        catch (Exception ex)
        {
            _simulationTimer.Stop();
            MessageBox.Show(
                this,
                "Симуляция остановлена из-за ошибки: " + ex.Message,
                "Ошибка симуляции",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        RefreshHeader();
        UpdateStatus();
        _tickCounter++;

        if (_tickCounter % 5 == 0 && _tabs.SelectedTab == _feedersPage)
        {
            RefreshFeederGrid();
        }

        if (_tickCounter % 10 == 0 && _tabs.SelectedTab == _journalPage)
        {
            RefreshJournalGrid();
        }
    }

    private void RefreshAll()
    {
        RefreshHeader();
        UpdateStatus();
        RefreshFeederGrid();
        RefreshScheduleGrid();
        RefreshJournalGrid();
        if (_isAdmin)
        {
            RefreshUserGrid();
            LoadSpeedCombo();
        }
    }

    private void RefreshCurrentTab()
    {
        if (_tabs.SelectedTab == _feedersPage)
        {
            RefreshFeederGrid();
        }
        else if (_tabs.SelectedTab == _schedulesPage)
        {
            RefreshScheduleGrid();
        }
        else if (_tabs.SelectedTab == _journalPage)
        {
            RefreshJournalGrid();
        }
        else if (_tabs.SelectedTab == _adminPage)
        {
            RefreshUserGrid();
            LoadSpeedCombo();
        }
    }

    private void RefreshHeader()
    {
        _userValueLabel.Text = $"{_user.DisplayName} ({DisplayNames.Role(_user.Role)})";
        _timeValueLabel.Text = _system.State.SimulationTime.ToString("dd.MM.yyyy HH:mm:ss");
        _speedValueLabel.Text = GetSpeedHeaderText(_system.State.SimulationSpeedMultiplier);
    }

    private static string GetSpeedHeaderText(int multiplier)
    {
        return multiplier switch
        {
            1 => "1× · реальное время",
            60 => "60× · 1 мин/сек",
            180 => "180× · 3 мин/сек",
            720 => "720× · 1 час / 5 сек",
            3600 => "3600× · 1 час/сек",
            _ => $"{multiplier}×"
        };
    }

    private void UpdateStatus()
    {
        _usersStatus.Text = $"Пользователей: {_system.UserCount}";
        _feedersStatus.Text = $"Кормушек: {_system.FeederCount}";
        _massStatus.Text = $"Выдано корма: {_system.TotalDispensedGrams:0.###} г";
    }

    private void RefreshFeederGrid()
    {
        var selectedId = GetSelectedId(_feederGrid);
        var feeders = _system.Feeders.GetVisibleFeeders(_user);
        var sameRows = _feederGrid.Rows.Count == feeders.Count &&
                       feeders.Select((feeder, index) =>
                           _feederGrid.Rows[index].Tag is Guid id && id == feeder.Id).All(match => match);

        if (!sameRows)
        {
            _feederGrid.SuspendLayout();
            _feederGrid.Rows.Clear();
            foreach (var feeder in feeders)
            {
                var index = _feederGrid.Rows.Add();
                _feederGrid.Rows[index].Tag = feeder.Id;
            }

            _feederGrid.ResumeLayout();
        }

        var owners = _system.State.Users.ToDictionary(user => user.Id, user => user.DisplayName);
        for (var index = 0; index < feeders.Count; index++)
        {
            UpdateFeederRow(_feederGrid.Rows[index], feeders[index], owners);
        }
        RefreshFeederDetails();

        if (feeders.Count == 0)
        {
            return;
        }

        if (selectedId is { } id && TrySelectRow(_feederGrid, id))
        {
            return;
        }

        if (_feederGrid.SelectedRows.Count == 0)
        {
            SelectFirstRow(_feederGrid);
        }
    }

    private void RefreshFeederDetails()
    {
        if (_feederDetails is null || _hopperProgress is null) return;
        var id = GetSelectedId(_feederGrid);
        var feeder = _system.Feeders.GetVisibleFeeders(_user).FirstOrDefault(item => item.Id == id);
        if (feeder is null)
        {
            _hopperProgress.Value = 0;
            _feederDetails.Text = "Выберите кормушку.";
            return;
        }
        _hopperProgress.Value = feeder.CapacityGrams <= 0 ? 0 : (int)Math.Clamp(feeder.HopperGrams / feeder.CapacityGrams * 100m, 0m, 100m);
        var next = _system.Schedules.GetNextFeeding(feeder.Id);
        var cat = feeder.ActiveFeeding is not null ? "ожидает завершения подачи" : feeder.BowlGrams > 0 ? "ест" : "миска пуста";
        _feederDetails.Text = $"{feeder.Name}\n\nТип: {DisplayNames.FeederTypeName(feeder.Type)}\nКорм в баке: {feeder.HopperGrams:0.##} / {feeder.CapacityGrams:0.##} г\nВ миске: {feeder.BowlGrams:0.##} г\nКот: {cat}\nРасписание: {_system.Schedules.GetAssignedScheduleName(feeder.Id) ?? "нет"}\nСледующее кормление: {(next is null ? "нет" : next.Value.Time.ToString("dd.MM HH:mm"))}\nМетки: {string.Join(", ", feeder.Labels)}";
    }

    private void UpdateFeederRow(
        DataGridViewRow row,
        Feeder feeder,
        IReadOnlyDictionary<Guid, string> owners)
    {
        var ownerName = owners.TryGetValue(feeder.OwnerId, out var name) ? name : "—";
        var scheduleName = _system.Schedules.GetAssignedScheduleName(feeder.Id) ?? "—";
        var labels = feeder.Labels.Count == 0 ? "—" : string.Join(", ", feeder.Labels);
        var state = feeder.ActiveFeeding is { } active
            ? $"Подача: {active.DispensedGrams:0.##} / {active.RequestedGrams:0.##} г"
            : "Ожидание";
        var sensors = new List<string>();
        if (feeder.IsHopperEmpty())
        {
            sensors.Add("Бак пуст");
        }

        if (feeder.BowlGrams <= 0m)
        {
            sensors.Add("Миска пуста");
        }

        var sensorsText = sensors.Count == 0 ? "—" : string.Join(" · ", sensors);

        row.Cells[0].Value = feeder.Name;
        row.Cells[1].Value = ownerName;
        row.Cells[2].Value = DisplayNames.FeederTypeName(feeder.Type);
        row.Cells[3].Value = $"{feeder.HopperGrams:0.###} / {feeder.CapacityGrams:0.###}";
        row.Cells[4].Value = feeder.BowlGrams.ToString("0.###");
        row.Cells[5].Value = labels;
        row.Cells[6].Value = scheduleName;
        var next = _system.Schedules.GetNextFeeding(feeder.Id);
        row.Cells[7].Value = next is null ? "—" : $"{next.Value.Time:dd.MM HH:mm} · день {next.Value.Feeding.Day} · {(feeder.Type == FeederType.Portioner ? $"{next.Value.Feeding.Portions} порц." : $"{next.Value.Feeding.TargetGrams:0.##} г")}";
        row.Cells[8].Value = state;
        row.Cells[9].Value = sensorsText;

        row.Cells[0].ToolTipText = feeder.Name;
        row.Cells[1].ToolTipText = ownerName;
        row.Cells[2].ToolTipText = DisplayNames.FeederTypeName(feeder.Type);
        row.Cells[5].ToolTipText = labels;
        row.Cells[6].ToolTipText = scheduleName;
        row.Cells[8].ToolTipText = state;
        row.Cells[9].ToolTipText = sensorsText;

        row.DefaultCellStyle.BackColor = feeder.ActiveFeeding is null
            ? Color.White
            : Color.FromArgb(255, 248, 224);
    }

    private void RefreshScheduleGrid()
    {
        var selectedId = GetSelectedId(_scheduleGrid);
        var schedules = _system.Schedules.GetSchedules(_user);

        _scheduleGrid.SuspendLayout();
        _scheduleGrid.Rows.Clear();
        foreach (var schedule in schedules)
        {
            var feedings = string.Join(
                "; ",
                schedule.Feedings
                    .OrderBy(feeding => feeding.Day)
                    .ThenBy(feeding => feeding.Time)
                    .Select(feeding => $"д{feeding.Day} {feeding.Time:HH:mm}"));
            var assigned = _system.Schedules.GetAssignedFeederCount(schedule.Id);
            var index = _scheduleGrid.Rows.Add(
                schedule.Name,
                $"{schedule.CycleDays} дн.",
                feedings,
                $"{assigned} корм.");
            _scheduleGrid.Rows[index].Tag = schedule.Id;
        }

        _scheduleGrid.ResumeLayout();

        if (schedules.Count == 0)
        {
            return;
        }

        if (selectedId is { } id && TrySelectRow(_scheduleGrid, id))
        {
            return;
        }

        SelectFirstRow(_scheduleGrid);
    }

    private void RefreshJournalGrid()
    {
        var selectedId = GetSelectedId(_journalGrid);
        var firstRow = _journalGrid.FirstDisplayedScrollingRowIndex;
        var allEntries = _system.Journal.GetVisibleEntries(_user);
        foreach (var name in allEntries.Select(entry => entry.FeederName).Where(name => !string.IsNullOrEmpty(name)).Distinct())
            if (!_journalFeederFilter.Items.Contains(name)) _journalFeederFilter.Items.Add(name!);
        foreach (var action in allEntries.Select(entry => entry.Action).Distinct())
            if (!_journalActionFilter.Items.Contains(action)) _journalActionFilter.Items.Add(action);
        var entries = allEntries
            .Where(entry => _journalFeederFilter.SelectedIndex <= 0 || entry.FeederName == (string)_journalFeederFilter.SelectedItem!)
            .Where(entry => _journalActionFilter.SelectedIndex <= 0 || entry.Action == (string)_journalActionFilter.SelectedItem!)
            .OrderByDescending(entry => entry.Time)
            .ToList();

        _journalGrid.SuspendLayout();
        _journalGrid.Rows.Clear();
        foreach (var entry in entries)
        {
            var result = entry.Result
                .Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal);
            var index = _journalGrid.Rows.Add(
                entry.Time.ToString("dd.MM.yyyy HH:mm:ss"),
                entry.UserName ?? "—",
                entry.FeederName ?? "—",
                entry.Action,
                result,
                entry.DispensedGrams?.ToString("0.###") ?? string.Empty);
            _journalGrid.Rows[index].Tag = entry.Id;
        }

        _journalGrid.ResumeLayout();
        if (firstRow >= 0 && firstRow < _journalGrid.Rows.Count) _journalGrid.FirstDisplayedScrollingRowIndex = firstRow;

        if (entries.Count == 0)
        {
            return;
        }

        if (selectedId is { } id && TrySelectRow(_journalGrid, id))
        {
            return;
        }

        SelectFirstRow(_journalGrid);
    }

    private void RefreshUserGrid()
    {
        if (_usersGrid is null || !_isAdmin)
        {
            return;
        }

        var users = _system.Accounts.GetAllUsers(_user);
        _usersGrid.SuspendLayout();
        _usersGrid.Rows.Clear();
        foreach (var user in users)
        {
            _usersGrid.Rows.Add(user.Login, user.DisplayName, DisplayNames.Role(user.Role));
        }

        _usersGrid.ResumeLayout();
    }

    private void LoadSpeedCombo()
    {
        if (_speedCombo is null)
        {
            return;
        }

        _loadingSpeed = true;
        try
        {
            _speedCombo.SelectedItem = SimulationSpeeds.All
                .FirstOrDefault(option => option.Multiplier == _system.State.SimulationSpeedMultiplier);
        }
        finally
        {
            _loadingSpeed = false;
        }
    }

    private void SpeedCombo_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingSpeed || _speedCombo?.SelectedItem is not SimulationSpeedOption option)
        {
            return;
        }

        var currentMultiplier = _system.State.SimulationSpeedMultiplier;
        if (option.Multiplier == currentMultiplier)
        {
            return;
        }

        try
        {
            _system.Feeders.SetSimulationSpeed(_user, option.Multiplier);
            _controller.SaveOrShow(this);
            RefreshHeader();
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Скорость симуляции", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            LoadSpeedCombo();
        }
    }

    private void FeedButton_Click(object? sender, EventArgs e)
    {
        Feeder feeder;
        try
        {
            feeder = RequireSelectedFeeder();
        }
        catch (DomainException ex)
        {
            MessageBox.Show(this, ex.Message, "Кормушка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new ManualFeedForm(feeder);
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var result = _system.Feeding.StartManualFeeding(_user, feeder.Id, dialog.Amount);
            _controller.SaveOrShow(this);
            MessageBox.Show(
                this,
                result.Message,
                "Ручная выдача",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Ручная выдача", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        RefreshFeederGrid();
        UpdateStatus();
    }

    private void ReplenishButton_Click(object? sender, EventArgs e)
    {
        Feeder feeder;
        try
        {
            feeder = RequireSelectedFeeder();
        }
        catch (DomainException ex)
        {
            MessageBox.Show(this, ex.Message, "Кормушка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new ReplenishForm(feeder);
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var total = _system.Feeders.ReplenishHopper(_user, feeder.Id, dialog.Grams);
            _controller.SaveOrShow(this);
            MessageBox.Show(
                this,
                $"Бак пополнен. Сейчас в баке {total:0.###} г.",
                "Пополнение",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Пополнение", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        RefreshFeederGrid();
        UpdateStatus();
    }

    private void LabelsButton_Click(object? sender, EventArgs e)
    {
        Feeder feeder;
        try
        {
            feeder = RequireSelectedFeeder();
        }
        catch (DomainException ex)
        {
            MessageBox.Show(this, ex.Message, "Кормушка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new LabelsForm(feeder.Labels);
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _system.Feeders.SetLabels(_user, feeder.Id, dialog.Labels);
            _controller.SaveOrShow(this);
            MessageBox.Show(this, "Метки сохранены.", "Метки", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Метки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        RefreshFeederGrid();
    }

    private void NewScheduleButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new ScheduleEditorForm(
            "Новое расписание",
            string.Empty,
            1,
            Array.Empty<ScheduledFeeding>());

        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var schedule = _system.Schedules.CreateSchedule(
                _user,
                dialog.ScheduleName,
                dialog.CycleDays,
                dialog.Feedings);
            _controller.SaveOrShow(this);
            RefreshScheduleGrid();
            TrySelectRow(_scheduleGrid, schedule.Id);
            MessageBox.Show(this, "Расписание создано.", "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void EditScheduleButton_Click(object? sender, EventArgs e)
    {
        Schedule schedule;
        try
        {
            schedule = RequireSelectedSchedule();
        }
        catch (DomainException ex)
        {
            MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new ScheduleEditorForm(
            "Изменение расписания",
            schedule.Name,
            schedule.CycleDays,
            schedule.Feedings);

        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _system.Schedules.UpdateSchedule(
                _user,
                schedule.Id,
                dialog.ScheduleName,
                dialog.CycleDays,
                dialog.Feedings);
            _controller.SaveOrShow(this);
            RefreshScheduleGrid();
            TrySelectRow(_scheduleGrid, schedule.Id);
            MessageBox.Show(this, "Расписание сохранено.", "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AssignScheduleButton_Click(object? sender, EventArgs e)
    {
        Schedule schedule;
        try
        {
            schedule = RequireSelectedSchedule();
        }
        catch (DomainException ex)
        {
            MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var feeders = _system.Feeders.GetVisibleFeeders(_user);
        if (feeders.Count == 0)
        {
            MessageBox.Show(this, "У вас нет кормушек для назначения.", "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var preselected = _system.State.Assignments
            .Where(assignment => assignment.ScheduleId == schedule.Id)
            .Select(assignment => assignment.FeederId)
            .ToHashSet();
        using var dialog = new AssignScheduleForm(schedule.Name, feeders, preselected);
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var count = _system.Schedules.AssignSchedule(_user, schedule.Id, dialog.SelectedFeederIds);
            _controller.SaveOrShow(this);
            RefreshScheduleGrid();
            RefreshFeederGrid();
            MessageBox.Show(
                this,
                $"Расписание назначено кормушкам: {count}.",
                "Расписания",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ImportScheduleButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Импорт расписания",
            Filter = "JSON (*.json)|*.json|Все файлы (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var schedule = _system.Schedules.ImportSchedule(_user, dialog.FileName);
            _controller.SaveOrShow(this);
            RefreshScheduleGrid();
            TrySelectRow(_scheduleGrid, schedule.Id);
            MessageBox.Show(
                this,
                $"Импортировано расписание «{schedule.Name}».",
                "Импорт",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportScheduleButton_Click(object? sender, EventArgs e)
    {
        Schedule schedule;
        try
        {
            schedule = RequireSelectedSchedule();
        }
        catch (DomainException ex)
        {
            MessageBox.Show(this, ex.Message, "Расписания", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Экспорт расписания",
            Filter = "JSON (*.json)|*.json",
            FileName = SanitizeFileName(schedule.Name) + ".json",
            DefaultExt = "json",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _system.Schedules.ExportSchedule(_user, schedule.Id, dialog.FileName);
            _controller.SaveOrShow(this);
            MessageBox.Show(
                this,
                "Расписание экспортировано.",
                "Экспорт",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportJournalButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Экспорт журнала",
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"journal_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            DefaultExt = "csv",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var count = _system.Journal.ExportCsv(_user, dialog.FileName, _controller.LogCsvExporter);
            _controller.SaveOrShow(this);
            RefreshJournalGrid();
            MessageBox.Show(
                this,
                $"Журнал экспортирован. Записей: {count}.",
                "Экспорт",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RegisterOwnerButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new RegisterOwnerForm();
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _system.Accounts.RegisterOwner(_user, dialog.Login, dialog.DisplayName, dialog.Password);
            _controller.SaveOrShow(this);
            RefreshUserGrid();
            UpdateStatus();
            MessageBox.Show(this, "Владелец зарегистрирован.", "Администрирование", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Администрирование", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AddFeederButton_Click(object? sender, EventArgs e)
    {
        var owners = _system.Accounts.GetOwners();
        if (owners.Count == 0)
        {
            MessageBox.Show(
                this,
                "Сначала зарегистрируйте хотя бы одного владельца.",
                "Администрирование",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new AddFeederForm(owners);
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _system.Feeders.AddFeeder(
                _user,
                dialog.OwnerId,
                dialog.FeederName,
                dialog.FeederType,
                dialog.CapacityGrams,
                dialog.InitialHopperGrams,
                dialog.PortionGrams,
                dialog.AugerRateGramsPerSecond);
            _controller.SaveOrShow(this);
            RefreshFeederGrid();
            UpdateStatus();
            MessageBox.Show(this, "Кормушка добавлена.", "Администрирование", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (DomainException ex)
        {
            _controller.SaveOrShow(this);
            MessageBox.Show(this, ex.Message, "Администрирование", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void LogoutButton_Click(object? sender, EventArgs e)
    {
        if (_logoutRequested)
        {
            return;
        }

        _simulationTimer.Stop();
        _autoSaveTimer.Stop();
        _system.Accounts.Logout(_user);
        _controller.SaveOrShow(this);
        _logoutRequested = true;
        Close();
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _simulationTimer.Stop();
        _autoSaveTimer.Stop();

        if (!_logoutRequested)
        {
            _system.Accounts.Logout(_user, "Приложение закрыто");
        }

        _controller.SaveOrShow(this);
    }

    private DialogResult ShowDialogPaused(Form dialog)
    {
        _simulationTimer.Stop();
        _clock.Reset();
        try
        {
            return dialog.ShowDialog(this);
        }
        finally
        {
            _clock.Restart();
            _simulationTimer.Start();
            RefreshAll();
        }
    }

    private Feeder RequireSelectedFeeder()
    {
        if (_feederGrid.SelectedRows.Count == 0 ||
            _feederGrid.SelectedRows[0].Tag is not Guid feederId)
        {
            throw new DomainException("Выберите кормушку в таблице.");
        }

        return _system.Feeders.GetVisibleFeeder(_user, feederId);
    }

    private Schedule RequireSelectedSchedule()
    {
        if (_scheduleGrid.SelectedRows.Count == 0 ||
            _scheduleGrid.SelectedRows[0].Tag is not Guid scheduleId)
        {
            throw new DomainException("Выберите расписание в таблице.");
        }

        return _system.Schedules.GetSchedules(_user)
            .FirstOrDefault(schedule => schedule.Id == scheduleId)
            ?? throw new DomainException("Расписание не найдено.");
    }

    private static Guid? GetSelectedId(DataGridView grid)
    {
        return grid.SelectedRows.Count > 0 && grid.SelectedRows[0].Tag is Guid id
            ? id
            : null;
    }

    private static bool TrySelectRow(DataGridView grid, Guid id)
    {
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.Tag is Guid rowId && rowId == id)
            {
                grid.ClearSelection();
                row.Selected = true;
                grid.CurrentCell = row.Cells[0];
                return true;
            }
        }

        return false;
    }

    private static void SelectFirstRow(DataGridView grid)
    {
        if (grid.Rows.Count == 0)
        {
            return;
        }

        grid.ClearSelection();
        grid.Rows[0].Selected = true;
        grid.CurrentCell = grid.Rows[0].Cells[0];
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(character => invalid.Contains(character) ? '_' : character).ToArray();
        var result = new string(chars).Trim();
        return result.Length == 0 ? "schedule" : result;
    }
}

