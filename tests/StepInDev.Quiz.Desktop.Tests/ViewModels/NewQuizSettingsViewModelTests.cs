using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class NewQuizSettingsViewModelTests
{
    [Test]
    public void TimeLimitMinutes_WhenCleared_StaysNullMidEdit()
    {
        using var host = CreateHost(NewQuizDefaults.Empty);
        var vm = new NewQuizSettingsViewModel(host.Shell)
        {
            IsPracticeMode = false,
            TimeLimitMinutes = 25
        };

        vm.TimeLimitMinutes = null;

        Assert.That(vm.TimeLimitMinutes, Is.Null);
        Assert.That(vm.IsTimeLimitMinutesEnabled, Is.True);
    }

    [Test]
    public async Task LoadAsync_ReadsStoredDefaults()
    {
        var stored = new NewQuizDefaults(QuizMode.Practice, 30, QuestionShuffle.ByPoints);
        using var host = CreateHost(stored);
        var vm = new NewQuizSettingsViewModel(host.Shell);

        await vm.LoadAsync();

        Assert.That(vm.IsPracticeMode, Is.True);
        Assert.That(vm.TimeLimitMinutes, Is.EqualTo(30));
        Assert.That(vm.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
        Assert.That(vm.IsTimeLimitMinutesEnabled, Is.False);
        Assert.That(vm.IsQuestionShuffleEnabled, Is.False);
    }

    [Test]
    public async Task LoadAsync_ControlMode_EnablesQuestionShuffle()
    {
        var stored = new NewQuizDefaults(QuizMode.Control, 25, QuestionShuffle.None);
        using var host = CreateHost(stored);
        var vm = new NewQuizSettingsViewModel(host.Shell);

        await vm.LoadAsync();

        Assert.That(vm.IsControlMode, Is.True);
        Assert.That(vm.QuestionShuffle, Is.EqualTo(QuestionShuffle.None));
        Assert.That(vm.IsQuestionShuffleNone, Is.True);
        Assert.That(vm.IsQuestionShuffleEnabled, Is.True);
        Assert.That(vm.IsTimeLimitMinutesEnabled, Is.True);
        Assert.That(vm.IsMarkScaleEnabled, Is.True);
    }

    [Test]
    public async Task SaveAsync_PersistsControlModeWithTimeLimit()
    {
        using var host = CreateHost(NewQuizDefaults.Empty);
        var vm = new NewQuizSettingsViewModel(host.Shell)
        {
            IsPracticeMode = false,
            TimeLimitMinutes = 18,
            QuestionShuffle = QuestionShuffle.None
        };
        var closed = false;
        vm.CloseRequested = () => closed = true;

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.That(closed, Is.True);
        Assert.That(host.Store.Current.Mode, Is.EqualTo(QuizMode.Control));
        Assert.That(host.Store.Current.TimeLimitMinutes, Is.EqualTo(18));
        Assert.That(host.Store.Current.QuestionShuffle, Is.EqualTo(QuestionShuffle.None));
    }

    [Test]
    public async Task SaveAsync_PracticeMode_KeepsQuestionShuffleValue()
    {
        using var host = CreateHost(NewQuizDefaults.Empty);
        var vm = new NewQuizSettingsViewModel(host.Shell)
        {
            IsPracticeMode = true,
            TimeLimitMinutes = 20,
            QuestionShuffle = QuestionShuffle.ByPoints
        };

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.That(vm.IsQuestionShuffleEnabled, Is.False);
        Assert.That(host.Store.Current.Mode, Is.EqualTo(QuizMode.Practice));
        Assert.That(host.Store.Current.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
    }

    private static Host CreateHost(NewQuizDefaults defaults) => new(defaults);

    private sealed class Host : IDisposable
    {
        private readonly ServiceProvider _provider;

        public Host(NewQuizDefaults defaults)
        {
            Store = new FakeNewQuizDefaultsStore(defaults);
            MarkScales = new FakeMarkScaleService(FakeMarkScaleService.Starter());
            _provider = new ServiceCollection()
                .AddSingleton<INewQuizDefaultsStore>(Store)
                .AddSingleton<IMarkScaleService>(MarkScales)
                .BuildServiceProvider();
            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            Shell.MarkScales = [FakeMarkScaleService.Starter()];
        }

        public FakeNewQuizDefaultsStore Store { get; }

        public FakeMarkScaleService MarkScales { get; }

        public MainViewModel Shell { get; }

        public void Dispose() => _provider.Dispose();
    }
}
