using CatFeeder.Storage;

namespace CatFeeder.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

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
