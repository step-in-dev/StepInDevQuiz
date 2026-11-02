using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class MainViewModelPortTests
{
    [Test]
    public void Port_WhenCleared_SnapsToDefault()
    {
        var shell = new MainViewModel
        {
            Port = 12345
        };

        shell.Port = null;

        Assert.That(shell.Port, Is.EqualTo(UiPreferences.DefaultPort));
    }
}
