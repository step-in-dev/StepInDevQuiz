using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class MainWindowTestHelpers
{
    /// <summary>
    /// Opens a <see cref="MainWindow"/> backed by an isolated temporary settings path
    /// so developer preferences on the host machine cannot leak into UI tests.
    /// </summary>
    public static MainWindow ShowIsolatedMainWindow(EditorTestHost host, double width, double height)
    {
        var settingsPath = Path.Combine(Path.GetTempPath(), $"stepindev-uitest-{Guid.NewGuid():N}.json");
        var window = new MainWindow(settingsPath)
        {
            Width = width,
            Height = height,
            DataContext = host.Shell,
        };
        window.Closed += (_, _) =>
        {
            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
