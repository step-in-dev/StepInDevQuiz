using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class MainViewModelVersionTests
{
    [Test]
    public void AppVersionText_MatchesAssemblyVersion_AndWindowTitleIsConstant()
    {
        var shell = new MainViewModel();
        var expectedVersion = typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

        Assert.That(shell.AppVersionText, Is.EqualTo($"v{expectedVersion}"));
        Assert.That(shell.WindowTitle, Is.EqualTo("StepInDev Quiz"));

        shell.IsServerRunning = true;
        Assert.That(shell.WindowTitle, Is.EqualTo("StepInDev Quiz"));
    }
}
