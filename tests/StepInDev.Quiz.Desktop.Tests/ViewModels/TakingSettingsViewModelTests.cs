using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TakingSettingsViewModelTests
{
    [Test]
    public void TimeLimitMinutes_WhenCleared_SnapsToDefault()
    {
        var vm = new TakingSettingsViewModel(new MainViewModel())
        {
            LimitTime = true,
            TimeLimitMinutes = 25
        };

        vm.TimeLimitMinutes = null;

        Assert.That(vm.TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));
    }
}
