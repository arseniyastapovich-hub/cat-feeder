using CatFeeder.Core.Models;
using CatFeeder.WinForms.Controls;

namespace CatFeeder.WinForms;

public sealed class SettingsView : UserControl
{
    public SettingsView(AppController controller, User user, Action showNotifications)
    {
        BackColor = LapkaTheme.Background;
        AutoScroll = true;
        Padding = new Padding(24, 16, 24, 24);
        var preferences = InterfaceSettings.For(controller.System.State, user.Id);
        InterfaceSettings.Current = preferences;
        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Margin = Padding.Empty
        };
        var sections = new List<Control>();
        void Save()
        {
            InterfaceSettings.Current = preferences;
            controller.System.State.ToastPreferences[user.Id] = preferences.NotificationsEnabled;
            controller.SaveOrShow(this);
            InterfaceSettings.NotifyChanged();
        }
        void Section(string title, string description, Action<FlowLayoutPanel> fill)
        {
            var panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
                BackColor = LapkaTheme.Surface, Padding = new Padding(20, 14, 20, 16),
                Margin = new Padding(0, 0, 0, 12)
            };
            panel.Controls.Add(new Label { Text = title, Font = LapkaTheme.Font(15, true),
                ForeColor = LapkaTheme.Text, AutoSize = true, Margin = Padding.Empty });
            panel.Controls.Add(new Label { Text = description, Font = LapkaTheme.Font(10),
                ForeColor = LapkaTheme.Muted, AutoSize = true, Margin = new Padding(0, 2, 0, 8) });
            fill(panel);
            sections.Add(panel);
            stack.Controls.Add(panel);
        }
        void Toggle(FlowLayoutPanel panel, string text, bool initial, Action<bool> change)
        {
            var toggle = new PreferenceToggle { Text = text, Checked = initial,
                BackColor = LapkaTheme.Surface, Width = 350, Margin = Padding.Empty };
            toggle.CheckedChanged += (_, _) => { change(toggle.Checked); Save(); };
            panel.Controls.Add(toggle);
        }
        Button ActionButton(string text, Action action)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 38 };
            LapkaTheme.StyleButton(button);
            button.Click += (_, _) => action();
            return button;
        }
        Section("Профиль", "Текущая учётная запись", panel =>
        {
            panel.Controls.Add(new Label { Text = $"{user.DisplayName} · {DisplayNames.Role(user.Role)}",
                Font = LapkaTheme.Font(12, true), ForeColor = LapkaTheme.Accent, AutoSize = true });
        });
        Section("Внешний вид", "Плотность элементов рабочего пространства", panel =>
            Toggle(panel, "Компактный интерфейс", preferences.Compact, value => preferences.Compact = value));
        Section("Уведомления", "Выберите события для всплывающих сообщений", panel =>
        {
            var categoryPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoSize = true, Margin = Padding.Empty };
            Toggle(panel, "Показывать всплывающие уведомления", preferences.NotificationsEnabled, value =>
            {
                preferences.NotificationsEnabled = value;
                categoryPanel.Enabled = value;
            });
            foreach (var (category, title) in new[]
            {
                (NotificationCategory.Information, "Сведения о действиях"),
                (NotificationCategory.Warning, "Предупреждения"),
                (NotificationCategory.Critical, "Критические события")
            })
                Toggle(categoryPanel, title, preferences.EnabledCategories.Contains(category), value =>
                {
                    if (value) preferences.EnabledCategories.Add(category);
                    else preferences.EnabledCategories.Remove(category);
                });
            categoryPanel.Enabled = preferences.NotificationsEnabled;
            panel.Controls.Add(categoryPanel);
            panel.Controls.Add(ActionButton("Открыть центр уведомлений", showNotifications));
        });
        Section("Анимация", "Настройте движение элементов интерфейса", panel =>
        {
            Toggle(panel, "Включить анимацию", preferences.AnimationsEnabled, value => preferences.AnimationsEnabled = value);
            Toggle(panel, "Уменьшить движение", preferences.ReduceMotion, value => preferences.ReduceMotion = value);
        });
        if (!Program.IsDemoSession)
            Section("Демонстрационный режим", "Отдельное окно с учебными данными", panel =>
                panel.Controls.Add(ActionButton("Открыть деморежим", () =>
                    AppController.OpenDemoWindow(FindForm() ?? (IWin32Window)this))));
        Section("О приложении", "Лапка · Учебный проект «Кормушка для кота»", _ => { });
        Controls.Add(stack);
        void ResizeSections()
        {
            int width = Math.Max(360, ClientSize.Width - Padding.Horizontal - SystemInformation.VerticalScrollBarWidth);
            foreach (var section in sections)
                section.MinimumSize = new Size(width, 0);
        }
        SizeChanged += (_, _) => ResizeSections();
        ResizeSections();
    }
}
