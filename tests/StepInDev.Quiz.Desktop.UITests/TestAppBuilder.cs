using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;

[assembly: AvaloniaTestApplication(typeof(StepInDev.Quiz.Desktop.UITests.TestAppBuilder))]

namespace StepInDev.Quiz.Desktop.UITests;

public static class TestAppBuilder
{
    // Headless drawing renders no pixels; Skia + bundled Inter is required for Screenshot.Capture and stable Cyrillic text.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<StepInDev.Quiz.Desktop.App>()
            .UseSkia()
            .UseHarfBuzz()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
