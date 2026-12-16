using System.Diagnostics;
using CatFeeder.Core.Models;
using CatFeeder.Core.Services;
using CatFeeder.WinForms.Analytics;
using CatFeeder.WinForms.Notifications;
using CatFeeder.WinForms.Views;

namespace CatFeeder.WinForms;

public sealed partial class MainForm : ScalableForm
{
    private readonly AppController _controller;
    private readonly CatFeederSystem _system;
    private readonly User _user;
    private readonly bool _isAdmin;
    private readonly System.Windows.Forms.Timer _simulationTimer;
    private readonly System.Windows.Forms.Timer _autoSaveTimer;
    private readonly Stopwatch _clock = new();

    private OverviewView _overview = null!;
    private AnalyticsView _analytics = null!;
    private FeederWorkspace? _feederWorkspace;
    private FeederMonitor? _feederMonitor;
    private ScheduleWorkspace _scheduleWorkspace = null!;
    private HistoryWorkspace _historyWorkspace = null!;
    private AdminWorkspace? _adminWorkspace;
    private SimulationWorkspace? _simulationWorkspace;
    private Guid? _selectedFeederId, _selectedScheduleId;
    private WorkspaceSidebar _sidebar = null!;
    private OwnerNavigation? _ownerNavigation;
    private OwnerOverviewView? _ownerOverview;
    private Label _pageTitle = null!;
    private Button _noticeButton = null!;
    private TabPage _overviewPage = null!, _analyticsPage = null!, _settingsPage = null!, _simulationPage = null!;
    private readonly Dictionary<string, TabPage> _pages = new();
    private HashSet<string> _noticeKeys = new();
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

    private bool _logoutRequested;
    private int _tickCounter;

    public MainForm(AppController controller, User user)
    {
        _controller = controller;
        _system = controller.System;
        _user = user;
        _isAdmin = user.Role == UserRole.Administrator;

        InterfaceSettings.Current = InterfaceSettings.For(_system.State, user.Id);
        InterfaceSettings.InitializeNotificationHistory(NotificationCenter.GetNotifications(_system, user));
        Text = "Лапка — кормушка для кота";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1200, 760);
        MinimumSize = new Size(760, 480);
        Font = new Font("Segoe UI", 9F);
        BackColor = LapkaTheme.Background;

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
    internal User CurrentUser => _user;
    internal bool LayoutReady { get; private set; }

    private void BuildUi()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            Margin = new Padding(0), Padding = new Padding(0), BackColor = LapkaTheme.Background };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _tabs = new WorkspacePages { Dock = DockStyle.Fill, Margin = new Padding(0) };
        TabPage AddPage(string name)
        {
            var page = new TabPage(name) { BackColor = LapkaTheme.Background, Padding = new Padding(0), Margin = new Padding(0) };
            _pages.Add(name, page);
            _tabs.TabPages.Add(page);
            return page;
        }
        string overviewName = _isAdmin ? "Обзор системы" : "Обзор";
        _overviewPage = AddPage(overviewName);
        if (_isAdmin) _adminPage = AddPage("Пользователи");
        _feedersPage = AddPage("Кормушки");
        _schedulesPage = AddPage("Расписания");
        _analyticsPage = AddPage("Статистика");
        _journalPage = AddPage("Журнал");
        if (_isAdmin) _simulationPage = AddPage("Управление симуляцией");
        _settingsPage = AddPage("Настройки");

        if (_isAdmin)
        {
            _feederMonitor = new FeederMonitor(_system, _user);
            _feederMonitor.ActionRequested += WorkspaceAction;
            _feedersPage.Controls.Add(_feederMonitor);
            _adminWorkspace = new AdminWorkspace(_system, _user);
            _adminWorkspace.ActionRequested += WorkspaceAction;
            _adminPage!.Controls.Add(_adminWorkspace);
            _simulationWorkspace = new SimulationWorkspace(_system, _user);
            _simulationWorkspace.ActionRequested += WorkspaceAction;
            _simulationWorkspace.SpeedRequested += SetSimulationSpeed;
            _simulationPage.Controls.Add(_simulationWorkspace);
        }
        else
        {
            _feederWorkspace = new FeederWorkspace(_system, _user);
            _feederWorkspace.ActionRequested += WorkspaceAction;
            _feedersPage.Controls.Add(_feederWorkspace);
        }
        _scheduleWorkspace = new ScheduleWorkspace(_system, _user);
        _scheduleWorkspace.ActionRequested += WorkspaceAction;
        _schedulesPage.Controls.Add(_scheduleWorkspace);
        _historyWorkspace = new HistoryWorkspace(_system, _user);
        _historyWorkspace.ActionRequested += WorkspaceAction;
        _journalPage.Controls.Add(_historyWorkspace);
        if (_isAdmin)
        {
            _overview = new OverviewView(_system, _user, FeederAction, Navigate) { Dock = DockStyle.Fill };
            _overviewPage.Controls.Add(_overview);
        }
        else
        {
            _ownerOverview = new OwnerOverviewView(_system, _user, FeederAction, Navigate) { Dock = DockStyle.Fill };
            _overviewPage.Controls.Add(_ownerOverview);
        }
        _analytics = new AnalyticsView(_system, _user) { Dock = DockStyle.Fill };
        _analyticsPage.Controls.Add(_analytics);
        _settingsPage.Controls.Add(new SettingsView(_controller, _user, ShowNotifications) { Dock = DockStyle.Fill });

        if (_isAdmin)
        {
            _sidebar = new WorkspaceSidebar(_pages.Keys, _user.DisplayName, DisplayNames.Role(_user.Role), Navigate,
                () => LogoutButton_Click(this, EventArgs.Empty)) { Dock = DockStyle.Fill };
            shell.Controls.Add(_sidebar, 0, 0);
        }
        else
        {
            shell.ColumnStyles.Clear();
            shell.ColumnCount = 1;
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.RowCount = 2;
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _ownerNavigation = new OwnerNavigation(_pages.Keys, _user.DisplayName, Navigate, ShowNotifications,
                () => Navigate("Настройки"), () => LogoutButton_Click(this, EventArgs.Empty)) { Dock = DockStyle.Fill };
            shell.Controls.Add(_ownerNavigation, 0, 0);
        }
        var work = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            Margin = new Padding(0), Padding = new Padding(0) };
        work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        work.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        work.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        work.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        work.Controls.Add(BuildWorkspaceHeader(), 0, 0);
        work.Controls.Add(_tabs, 0, 1);
        var footer = new StatusStrip { Dock = DockStyle.Fill, SizingGrip = false, AutoSize = true,
            BackColor = LapkaTheme.Surface, ForeColor = LapkaTheme.Muted };
        _usersStatus = new ToolStripStatusLabel();
        _feedersStatus = new ToolStripStatusLabel();
        _massStatus = new ToolStripStatusLabel();
        footer.Items.Add(_usersStatus); footer.Items.Add(new ToolStripSeparator());
        footer.Items.Add(_feedersStatus); footer.Items.Add(new ToolStripSeparator()); footer.Items.Add(_massStatus);
        if (!_isAdmin)
        {
            footer.BackColor = Color.FromArgb(252, 249, 243);
            footer.ForeColor = Color.FromArgb(50, 21, 37);
            footer.Font = LapkaTheme.Font(11);
            footer.Items.Add(new ToolStripStatusLabel { Spring = true });
            var history = new ToolStripStatusLabel("Все события ↗") { IsLink = true, LinkColor = Color.FromArgb(169, 54, 15) };
            history.Click += (_, _) => Navigate("Журнал");
            footer.Items.Add(history);
        }
        work.Controls.Add(footer, 0, 2);
        shell.Controls.Add(work, _isAdmin ? 1 : 0, _isAdmin ? 0 : 1);
        Controls.Add(shell);
        bool? compactNavigation = null, compactHeader = null;
        void AdaptWorkspace()
        {
            if (!LayoutReady || !IsHandleCreated || !Visible) return;
            float scale = DeviceDpi / 96f;
            bool narrow = InterfaceSettings.Current.Compact || ClientSize.Width / scale < 1050;
            if (_isAdmin && compactNavigation != narrow)
            {
                compactNavigation = narrow;
                shell.ColumnStyles[0].Width = LogicalToDeviceUnits(narrow ? 68 : 224);
                _sidebar.SetCompact(narrow);
            }
            var header = (TableLayoutPanel)work.GetControlFromPosition(0, 0)!;
            bool stacked = _isAdmin && ClientSize.Width / scale - (narrow ? 68 : 224) < 800;
            if (!_isAdmin) SetPageTitle(_tabs.SelectedTab?.Text ?? "Обзор");
            if (compactHeader != stacked)
            {
                compactHeader = stacked;
                var info = header.GetControlFromPosition(1, 0) ?? header.GetControlFromPosition(0, 1)!;
                header.SuspendLayout();
                header.ColumnStyles.Clear(); header.RowStyles.Clear();
                header.ColumnCount = stacked ? 1 : 2; header.RowCount = stacked ? 2 : 1;
                header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                if (!stacked) header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                if (stacked) { header.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30))); header.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); }
                header.SetCellPosition(info, new TableLayoutPanelCellPosition(stacked ? 0 : 1, stacked ? 1 : 0));
                work.RowStyles[0].Height = LogicalToDeviceUnits(stacked ? 96 : 64);
                header.ResumeLayout(true);
            }
        }
        ClientSizeChanged += (_, _) => AdaptWorkspace();
        Shown += (_, _) => AdaptWorkspace();
        EventHandler settingsChanged = (_, _) => { AdaptWorkspace(); _overview?.RefreshLayout(); _ownerOverview?.PerformLayout(); };
        InterfaceSettings.Changed += settingsChanged;
        FormClosed += (_, _) => InterfaceSettings.Changed -= settingsChanged;
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            var name = _tabs.SelectedTab?.Text ?? overviewName;
            SetPageTitle(name);
            _sidebar?.SelectPage(name);
            _ownerNavigation?.SelectPage(name);
            RefreshCurrentTab();
        };
        Navigate(overviewName);
        _noticeKeys = NotificationCenter.GetNotifications(_system, _user).Select(n => n.Key).ToHashSet();
    }

    private Control BuildWorkspaceHeader()
    {
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = _isAdmin ? LapkaTheme.Surface : Color.FromArgb(252, 249, 243), Padding = new Padding(20, 8, 12, 8), Margin = new Padding(0) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _pageTitle = new Label { Font = LapkaTheme.Font(17, true), ForeColor = LapkaTheme.Text,
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        header.Controls.Add(_pageTitle, 0, 0);
        var info = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Padding = new Padding(0) };
        _timeValueLabel = new Label { Font = LapkaTheme.Font(10, true), ForeColor = LapkaTheme.Text,
            AutoSize = true, Margin = new Padding(8, 12, 8, 0) };
        _speedValueLabel = new Label { Font = LapkaTheme.Font(9), ForeColor = LapkaTheme.AccentDark,
            AutoSize = true, Margin = new Padding(4, 13, 8, 0) };
        _noticeButton = new Button { Text = "Уведомления", AutoSize = true, Height = 36, Margin = new Padding(4, 2, 0, 0) };
        LapkaTheme.StyleButton(_noticeButton);
        _noticeButton.Click += (_, _) => ShowNotifications();
        if (!_isAdmin) { _noticeButton.Visible = false; _timeValueLabel.Font = LapkaTheme.Font(15, true);
            _pageTitle.Font = LapkaTheme.Font(30, true); _pageTitle.ForeColor = Color.FromArgb(50, 21, 37); }
        info.Controls.Add(_timeValueLabel); info.Controls.Add(_speedValueLabel); info.Controls.Add(_noticeButton);
        header.Controls.Add(info, 1, 0);
        return header;
    }

    private void Navigate(string page)
    {
        if (_pages.TryGetValue(page, out var target))
        {
            _tabs.SelectedTab = target;
            SetPageTitle(page);
            _sidebar?.SelectPage(page);
            _ownerNavigation?.SelectPage(page);
        }
    }

    private void SetPageTitle(string page)
    {
        bool overview = page is "Обзор" or "Обзор системы";
        int hour = _system.State.SimulationTime.Hour;
        string greeting = hour < 6 ? "Доброй ночи" : hour < 12 ? "Доброе утро" : hour < 18 ? "Добрый день" : "Добрый вечер";
        string title = overview ? $"{greeting}, {_user.DisplayName}!" : page switch
        {
            "Статистика" => "Аналитика", "Журнал" => "История", "Управление симуляцией" => "Симуляция", _ => page
        };
        if (_pageTitle.Text != title) _pageTitle.Text = title;
        float size = overview && !_isAdmin ? (ClientSize.Width < LogicalToDeviceUnits(910) ? 18 : 26) : overview ? 21 : 17;
        if (_pageTitle.Font.Size != size) _pageTitle.Font = LapkaTheme.Font(size, true);
    }

    private void FeederAction(Feeder feeder, string action)
    {
        _selectedFeederId = feeder.Id;
        if (action == "Назначить") { AssignFromFeeder(); return; }
        if (action == "Расписание")
        {
            Navigate("Расписания");
            var scheduleId = _system.Schedules.GetAssignment(feeder.Id)?.ScheduleId;
            if (scheduleId.HasValue) _scheduleWorkspace.SelectItem(scheduleId.Value);
        }
        else
        {
            if (action is "Покормить" or "Пополнить")
            {
                if (action == "Покормить") FeedButton_Click(this, EventArgs.Empty);
                if (action == "Пополнить") ReplenishButton_Click(this, EventArgs.Empty);
            }
        }
    }

    private void WorkspaceAction(string action, Guid? id)
    {
        if (id.HasValue)
        {
            if (action is "feed" or "replenish" or "labels" or "assign") _selectedFeederId = id;
            else _selectedScheduleId = id;
        }
        switch (action)
        {
            case "feed": FeedButton_Click(this, EventArgs.Empty); break;
            case "replenish": ReplenishButton_Click(this, EventArgs.Empty); break;
            case "labels": LabelsButton_Click(this, EventArgs.Empty); break;
            case "assign": AssignFromFeeder(); break;
            case "new-schedule": NewScheduleButton_Click(this, EventArgs.Empty); break;
            case "edit-schedule": EditScheduleButton_Click(this, EventArgs.Empty); break;
            case "assign-schedule": AssignScheduleButton_Click(this, EventArgs.Empty); break;
            case "import-schedule": ImportScheduleButton_Click(this, EventArgs.Empty); break;
            case "export-schedule": ExportScheduleButton_Click(this, EventArgs.Empty); break;
            case "export-journal": ExportJournalButton_Click(this, EventArgs.Empty); break;
            case "register-owner": RegisterOwnerButton_Click(this, EventArgs.Empty); break;
            case "add-feeder": AddFeederButton_Click(this, EventArgs.Empty); break;
            case "pause":
                _system.Simulation.SetPaused(_user, !_system.State.SimulationPaused);
                _clock.Restart(); _controller.SaveOrShow(this); RefreshAll(); break;
        }
    }

    private void AssignFromFeeder()
    {
        var feeder = RequireSelectedFeeder();
        var schedules = _system.Schedules.GetSchedules(_user);
        var menu = new ContextMenuStrip();
        foreach (var schedule in schedules)
        {
            var item = menu.Items.Add(schedule.Name);
            item.Click += (_, _) =>
            {
                try
                {
                    _system.Schedules.AssignSchedule(_user, schedule.Id, new[] { feeder.Id });
                    _controller.SaveOrShow(this); RefreshAll();
                }
                catch (DomainException ex) { MessageBox.Show(this, ex.Message, "Расписание", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
        }
        if (menu.Items.Count == 0) menu.Items.Add("Нет расписаний").Enabled = false;
        if (_system.Schedules.GetAssignment(feeder.Id) is not null)
        {
            menu.Items.Add("Снять расписание").Click += (_, _) =>
            {
                try { _system.Schedules.UnassignSchedule(_user, feeder.Id); _controller.SaveOrShow(this); RefreshAll(); }
                catch (DomainException ex) { MessageBox.Show(this, ex.Message, "Расписание", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
        }
        menu.Closed += (_, _) => menu.Dispose();
        menu.Show(this, new Point(LogicalToDeviceUnits(48), LogicalToDeviceUnits(300)));
    }

    private void SetSimulationSpeed(int multiplier)
    {
        try { _system.Feeders.SetSimulationSpeed(_user, multiplier); _controller.SaveOrShow(this); RefreshAll(); }
        catch (DomainException ex) { MessageBox.Show(this, ex.Message, "Скорость симуляции", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void ShowNotifications()
    {
        using var center = new NotificationCenter(_system, _user);
        ShowDialogPaused(center);
        _controller.SaveOrShow(this, quiet: true);
        UpdateNotifications();
    }

    private void ShowFeedback(string title, string message)
    {
        if (!InterfaceSettings.Current.NotificationsEnabled) return;
        NotificationToast.Show(this, new AppNotification(Guid.NewGuid().ToString(), title, message,
            NotificationSeverity.Information, _system.State.SimulationTime, null));
    }

    private void UpdateNotifications()
    {
        var notices = NotificationCenter.GetNotifications(_system, _user);
        int unread = notices.Count(n => !InterfaceSettings.Current.ReadNotificationKeys.Contains(n.Key));
        _noticeButton.Text = $"Уведомления · {unread}";
        _ownerNavigation?.SetUnread(unread);
        if (InterfaceSettings.Current.NotificationsEnabled)
        {
            foreach (var notice in notices.Where(n => !_noticeKeys.Contains(n.Key) && InterfaceSettings.Allows(n)).Take(1))
                if (Visible) NotificationToast.Show(this, notice);
        }
        _noticeKeys = notices.Select(n => n.Key).ToHashSet();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // Главное окно перестраивает страницы под доступную область.
        AutoScrollMinSize = Size.Empty;
        AutoScroll = false;
        var area = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(LogicalToDeviceUnits(680), area.Width), Math.Min(LogicalToDeviceUnits(380), area.Height));

    }

    private void MainForm_Shown(object? sender, EventArgs e)
    {
        LayoutReady = true;
        _overview?.InitializeLayout();
        // Перестройка после первоначального масштабирования.
        OnClientSizeChanged(EventArgs.Empty);
        RefreshAll();
        _clock.Restart();
        _simulationTimer.Start();
        _autoSaveTimer.Start();
    }

    private void SimulationTimer_Tick(object? sender, EventArgs e)
    {
        var elapsed = _clock.Elapsed;
        _clock.Restart();
        if (_system.State.SimulationPaused)
        {
            if (_tabs.SelectedTab == _overviewPage) _ownerOverview?.Tick();
            return;
        }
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
        if (_tabs.SelectedTab == _overviewPage) _ownerOverview?.Tick();
        _tickCounter++;
        if (_tickCounter % 10 == 0)
        {
            UpdateStatus();
            if (_tabs.SelectedTab == _overviewPage) { _overview?.RefreshData(); _ownerOverview?.RefreshData(); }
            if (_tabs.SelectedTab == _analyticsPage) _analytics.RefreshData();
            if (_tabs.SelectedTab == _simulationPage) _simulationWorkspace?.RefreshData();
            UpdateNotifications();
        }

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
        _overview?.RefreshData(); _ownerOverview?.RefreshData();
        if (_tabs.SelectedTab == _analyticsPage) _analytics.RefreshData();
        UpdateNotifications();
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
        if (_tabs.SelectedTab == _overviewPage) { _overview?.RefreshData(); _ownerOverview?.RefreshData(); }
        else if (_tabs.SelectedTab == _analyticsPage) _analytics.RefreshData();
        else if (_tabs.SelectedTab == _feedersPage)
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
        else if (_tabs.SelectedTab == _simulationPage) _simulationWorkspace?.RefreshData();
        else if (_tabs.SelectedTab == _adminPage)
        {
            RefreshUserGrid();
            LoadSpeedCombo();
        }
    }

    private void RefreshHeader()
    {
        if (_tabs.SelectedTab == _overviewPage) SetPageTitle(_overviewPage.Text);
        _timeValueLabel.Text = _system.State.SimulationTime.ToString(_isAdmin ? "dd.MM.yyyy HH:mm:ss" : "HH:mm");
        _speedValueLabel.Text = !_isAdmin ? (_system.State.SimulationPaused ? "Симуляция на паузе" : $"Симуляция ×{_system.State.SimulationSpeedMultiplier}") : _system.State.SimulationPaused
            ? "Пауза"
            : GetSpeedHeaderText(_system.State.SimulationSpeedMultiplier);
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
        _massStatus.Text = $"Выдано за всё время: {_system.TotalDispensedGrams:0.###} г";
    }

    private void RefreshFeederGrid() { _feederWorkspace?.RefreshData(); _feederMonitor?.RefreshData(); }
    private void RefreshScheduleGrid() => _scheduleWorkspace.RefreshData();
    private void RefreshJournalGrid() => _historyWorkspace.RefreshData();
    private void RefreshUserGrid() => _adminWorkspace?.RefreshData();
    private void LoadSpeedCombo() => _simulationWorkspace?.RefreshData();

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
            ShowFeedback("Ручная выдача", result.Message);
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
            UpdateNotifications();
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
            ShowFeedback("Метки", "Метки сохранены.");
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
            _selectedScheduleId = schedule.Id;
            _scheduleWorkspace.SelectItem(schedule.Id);
            ShowFeedback("Расписания", "Расписание создано.");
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
            _selectedScheduleId = schedule.Id;
            _scheduleWorkspace.SelectItem(schedule.Id);
            ShowFeedback("Расписания", "Расписание сохранено.");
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
        var current = feeders.ToDictionary(feeder => feeder.Id, feeder => _system.Schedules.GetAssignedScheduleName(feeder.Id));
        using var dialog = new AssignScheduleForm(schedule.Name, feeders, preselected, current);
        if (ShowDialogPaused(dialog) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _system.Schedules.SetScheduleAssignments(_user, schedule.Id, dialog.SelectedFeederIds);
            _controller.SaveOrShow(this);
            RefreshScheduleGrid();
            RefreshFeederGrid();
            MessageBox.Show(
                this,
                $"Назначения сохранены. Выбрано кормушек: {dialog.SelectedFeederIds.Count}.",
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
            _selectedScheduleId = schedule.Id;
            _scheduleWorkspace.SelectItem(schedule.Id);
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
            ShowFeedback("Пользователи", "Владелец зарегистрирован.");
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
            ShowFeedback("Кормушки", "Кормушка добавлена.");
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

    private Feeder RequireSelectedFeeder() =>
        _system.Feeders.GetVisibleFeeder(_user, _selectedFeederId ?? throw new DomainException("Выберите кормушку."));

    private Schedule RequireSelectedSchedule() =>
        _system.Schedules.GetSchedules(_user).FirstOrDefault(s => s.Id == _selectedScheduleId)
        ?? throw new DomainException("Выберите расписание.");

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(character => invalid.Contains(character) ? '_' : character).ToArray();
        var result = new string(chars).Trim();
        return result.Length == 0 ? "schedule" : result;
    }
}

