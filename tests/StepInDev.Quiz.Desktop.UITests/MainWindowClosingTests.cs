using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class MainWindowClosingTests
{
    [AvaloniaTest]
    public void OnClosing_WhenFlushCompletesSynchronously_ClosesWithoutCancelling()
    {
        var settingsPath = CreateTempSettingsPath();
        try
        {
            using var host = new EditorTestHost();
            var window = new MainWindow(settingsPath)
            {
                Width = 900,
                Height = 600,
                DataContext = host.Shell
            };
            var closingCancels = new List<bool>();
            window.Closing += (_, args) => closingCancels.Add(args.Cancel);
            window.Show();
            Dispatcher.UIThread.RunJobs();

            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.That(closingCancels, Is.EqualTo([false]));
            Assert.That(window.IsVisible, Is.False);
            Assert.That(File.Exists(settingsPath), Is.True);
        }
        finally
        {
            TryDeleteFile(settingsPath);
        }
    }

    [AvaloniaTest]
    public void OnClosing_WhenFlushIsAsync_CancelsOnceThenClosesAfterFlush()
    {
        var settingsPath = CreateTempSettingsPath();
        try
        {
            using var host = new EditorTestHost();
            var editor = new QuizEditorViewModel(host.Shell, host.Shell.QuizWorkspace, host.Seed);
            host.Shell.QuizWorkspace.AttachEditorForTests(editor);

            var saveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var saveEnteredCount = 0;
            host.QuizService.BeforeSaveAsync = async cancellationToken =>
            {
                Interlocked.Increment(ref saveEnteredCount);
                saveStarted.TrySetResult();
                await releaseSave.Task.WaitAsync(cancellationToken);
            };

            var window = new MainWindow(settingsPath)
            {
                Width = 900,
                Height = 600,
                DataContext = host.Shell
            };
            var closingCancels = new List<bool>();
            window.Closing += (_, args) => closingCancels.Add(args.Cancel);
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // Edit after the window is shown so the 400 ms debounce cannot fire during setup.
            editor.Title = "Изменённый заголовок";
            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.That(window.IsVisible, Is.True);
            Assert.That(closingCancels, Is.EqualTo([true]));
            UiPump.Until(() => saveStarted.Task.IsCompleted, TimeSpan.FromSeconds(2));

            // Second close attempt while flush is still pending stays cancelled without starting another flush.
            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.That(saveEnteredCount, Is.EqualTo(1));
            Assert.That(closingCancels, Is.EqualTo([true, true]));
            Assert.That(window.IsVisible, Is.True);

            releaseSave.SetResult();
            UiPump.Until(() => !window.IsVisible, TimeSpan.FromSeconds(2));

            Assert.That(host.QuizService.SaveCallCount, Is.EqualTo(1));
            Assert.That(host.QuizService.LastSaved?.Title, Is.EqualTo("Изменённый заголовок"));
            Assert.That(closingCancels, Is.EqualTo([true, true, false]));
            Assert.That(File.Exists(settingsPath), Is.True);
        }
        finally
        {
            TryDeleteFile(settingsPath);
        }
    }

    [AvaloniaTest]
    public async Task OnClosing_PersistsModifiedLayoutWidthsOnlyOnClose()
    {
        var settingsPath = CreateTempSettingsPath();
        try
        {
            using var host = new EditorTestHost();
            await host.Shell.QuizWorkspace.LoadAsync();
            var window = new MainWindow(settingsPath)
            {
                Width = 900,
                Height = 600,
                DataContext = host.Shell
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            host.Shell.TreePaneWidth = 410;
            host.Shell.QuizWorkspace.AttemptsPanel.NameColumnWidth = 280;
            Dispatcher.UIThread.RunJobs();

            Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));

            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.That(window.IsVisible, Is.False);
            Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(1));
            var saved = await host.UiPreferences.Load();
            Assert.That(saved.TreePaneWidth, Is.EqualTo(410));
            Assert.That(saved.AttemptsNameColumnWidth, Is.EqualTo(280));
        }
        finally
        {
            TryDeleteFile(settingsPath);
        }
    }

    private static string CreateTempSettingsPath() =>
        Path.Combine(Path.GetTempPath(), $"stepindev-mainwindow-close-{Guid.NewGuid():N}.json");

    private static void TryDeleteFile(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
