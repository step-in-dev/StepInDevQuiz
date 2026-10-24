using Avalonia.Headless;
using Avalonia.Headless.NUnit;

[assembly: AvaloniaTestApplication(typeof(StepInDev.Quiz.Desktop.UITests.TestAppBuilder))]

namespace StepInDev.Quiz.Desktop.UITests;

public static class TestAppBuilder
{
    public static Avalonia.AppBuilder BuildAvaloniaApp() =>
        Avalonia.AppBuilder.Configure<StepInDev.Quiz.Desktop.App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
