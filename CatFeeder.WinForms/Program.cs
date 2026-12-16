using CatFeeder.Storage;

namespace CatFeeder.WinForms;

internal static class Program
{
    public static bool IsDemoSession { get; private set; }

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Contains("--demo", StringComparer.OrdinalIgnoreCase))
        {
            IsDemoSession = true;
            // Отдельное состояние не затрагивает основной профиль.
            Environment.SetEnvironmentVariable("CATFEEDER_STATE_PATH",
                Path.Combine(Path.GetTempPath(), "LapkaDemo", Guid.NewGuid().ToString("N"), "state.json"));
        }

        AppController controller;
        try
        {
            controller = AppController.Open();
        }
        catch (Exception ex) when (ex is StateStorageException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                ex.Message,
                "Не удалось открыть состояние",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Непредвиденная ошибка при запуске: " + ex.Message,
                "Кормушка для кота",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        while (true)
        {
            using var login = new LoginForm(controller);
            if (login.ShowDialog() != DialogResult.OK || login.AuthenticatedUser is null)
            {
                break;
            }

            using var main = new MainForm(controller, login.AuthenticatedUser);
            Application.Run(main);

            if (!main.LogoutRequested)
            {
                break;
            }
        }
    }
}
