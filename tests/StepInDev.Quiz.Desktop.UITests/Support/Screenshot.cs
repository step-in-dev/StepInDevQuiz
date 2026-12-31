using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace StepInDev.Quiz.Desktop.UITests.Support;

/// <summary>
/// Captures a shown headless window. The PNG is written only when <c>STEPINDEV_SCREENSHOT_DIR</c> is set,
/// so regular test runs never write files.
/// </summary>
internal static class Screenshot
{
    public const string DirectoryVariable = "STEPINDEV_SCREENSHOT_DIR";

    /// <returns>Saved file path, or <c>null</c> when saving is disabled.</returns>
    public static string? Capture(TopLevel window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var directory = Environment.GetEnvironmentVariable(DirectoryVariable);
        if (string.IsNullOrWhiteSpace(directory))
        {
            window.UpdateLayout();
            return null;
        }

        using var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("Window produced no frame; call Show() before capturing.");

        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".png");
        frame.Save(path, PngBitmapEncoderOptions.Default);
        TestContext.AddTestAttachment(path);
        return path;
    }
}
