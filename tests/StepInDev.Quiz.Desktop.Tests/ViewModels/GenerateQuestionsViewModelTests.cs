using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class GenerateQuestionsViewModelTests
{
    [Test]
    public async Task LoadAsync_AppliesAdditionalCountAndLeavesPromptEmpty()
    {
        using var host = new Host(QuizContentFixtures.SingleChoiceQuiz());
        host.Preferences.Stored = new GenerationPreferences(
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.Matching,
            10,
            AssignPoints: false,
            QuizPrompt: "Эквивалентные дроби")
        {
            QuizMaterials = [MaterialSelection.Folder("/materials")],
            AdditionalQuestionCount = 7
        };

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/materials") }));
        Assert.That(host.ViewModel.SelectedDifficultyOption.Value, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.ViewModel.IncludeSingleChoice, Is.True);
        Assert.That(host.ViewModel.IncludeMatching, Is.True);
        Assert.That(host.ViewModel.IncludeMultipleChoice, Is.False);
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(7));
        Assert.That(host.ViewModel.AssignPoints, Is.False);
        Assert.That(host.ViewModel.Prompt, Is.Empty);
    }

    [Test]
    public async Task LoadAsync_ClampsAdditionalCountToRemainingCapacity()
    {
        using var host = new Host(QuizContentFixtures.ManyQuestionsQuiz(QuizLimits.MaxQuestionsPerQuiz - 2));
        host.Preferences.Stored = new GenerationPreferences { AdditionalQuestionCount = 10 };

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.MaxQuestionCount, Is.EqualTo(2));
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(2));
    }

    [Test]
    public void CanGenerate_EmptyPrompt_AllowedWhenQuizHasUsableQuestions()
    {
        using var host = new Host(QuizContentFixtures.SingleChoiceQuiz());

        Assert.That(host.ViewModel.IsPromptOptional, Is.True);
        Assert.That(host.ViewModel.PromptLabel, Is.EqualTo("Пожелания (необязательно)"));
        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void CanGenerate_EmptyPrompt_RejectedWhenOnlyBlankDraftsExist()
    {
        using var host = new Host(QuizContentFixtures.SingleChoiceQuiz(prompt: "   "));

        Assert.That(host.ViewModel.ExistingUsableQuestionCount, Is.EqualTo(0));
        Assert.That(host.ViewModel.IsPromptOptional, Is.False);
        Assert.That(host.ViewModel.PromptLabel, Is.EqualTo("Тема и акцент"));
        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.False);

        host.ViewModel.Prompt = "Вложенные циклы";
        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void CanGenerate_FalseWhenNoHeadroomOrNoTypes()
    {
        using var full = new Host(QuizContentFixtures.ManyQuestionsQuiz(QuizLimits.MaxQuestionsPerQuiz));
        Assert.That(full.ViewModel.MaxQuestionCount, Is.EqualTo(0));
        Assert.That(full.ViewModel.GenerateCommand.CanExecute(null), Is.False);

        using var host = new Host(QuizContentFixtures.SingleChoiceQuiz());
        host.ViewModel.IncludeSingleChoice = false;
        host.ViewModel.IncludeMultipleChoice = false;
        host.ViewModel.IncludeOpenText = false;
        host.ViewModel.IncludeOrder = false;
        host.ViewModel.IncludeMatching = false;
        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void AttemptsWarning_HiddenWhenZero_ShownWithPluralWhenPositive()
    {
        using var none = new Host(QuizContentFixtures.SingleChoiceQuiz());
        Assert.That(none.ViewModel.ShowAttemptsWarning, Is.False);
        Assert.That(none.ViewModel.AttemptsWarningText, Is.Empty);

        using var one = new Host(QuizContentFixtures.SingleChoiceQuiz(), existingAttemptCount: 1);
        Assert.That(one.ViewModel.ShowAttemptsWarning, Is.True);
        Assert.That(one.ViewModel.AttemptsWarningText, Is.EqualTo(
            "У теста уже есть 1 результат. Завершённые попытки не изменятся; если тест проходят сейчас, новые вопросы повлияют на текущий результат."));
        Assert.That(one.ViewModel.AttemptsWarningText, Does.Not.Contain("следующих прохождениях"));

        using var few = new Host(QuizContentFixtures.SingleChoiceQuiz(), existingAttemptCount: 3);
        Assert.That(few.ViewModel.AttemptsWarningText, Does.Contain("3 результата"));
    }

    [Test]
    public async Task Generate_SavesAdditionalCountWithoutTouchingQuizPromptOrCount()
    {
        using var host = new Host(QuizContentFixtures.SingleChoiceQuiz());
        host.Preferences.Stored = new GenerationPreferences(
            QuestionCount: 10,
            QuizPrompt: "дроби")
        {
            AdditionalQuestionCount = 5
        };
        host.ViewModel.QuestionCount = 7;
        host.ViewModel.Prompt = "вложенные циклы";
        host.ViewModel.GenerateOverride = (_, _, _) =>
            Task.FromResult(new GeneratedQuestionsResult([], 7));

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(host.Preferences.Stored.AdditionalQuestionCount, Is.EqualTo(7));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(10));
        Assert.That(host.Preferences.Stored.QuizPrompt, Is.EqualTo("дроби"));
        Assert.That(host.ViewModel.Result, Is.Not.Null);
    }

    [Test]
    public async Task Generate_WhenQuestionCountCleared_UsesDefaultAdditionalCount()
    {
        using var host = new Host(QuizContentFixtures.SingleChoiceQuiz());
        host.ViewModel.QuestionCount = null;
        QuizQuestionAdditionRequest? captured = null;
        host.ViewModel.GenerateOverride = (request, _, _) =>
        {
            captured = request;
            return Task.FromResult(new GeneratedQuestionsResult([], request.QuestionCount));
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultAdditionalQuestionCount));
        Assert.That(
            host.Preferences.Stored.AdditionalQuestionCount,
            Is.EqualTo(QuizGenerationService.DefaultAdditionalQuestionCount));
    }

    [Test]
    public async Task Generate_WhenCapacityClampsCount_DoesNotOverwriteSavedAdditionalCount()
    {
        using var host = new Host(QuizContentFixtures.ManyQuestionsQuiz(QuizLimits.MaxQuestionsPerQuiz - 2));
        host.Preferences.Stored = new GenerationPreferences { AdditionalQuestionCount = 10 };
        await host.ViewModel.LoadAsync();
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(2));
        host.ViewModel.GenerateOverride = (_, _, _) =>
            Task.FromResult(new GeneratedQuestionsResult([], 2));

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(host.Preferences.Stored.AdditionalQuestionCount, Is.EqualTo(10));
    }

    [Test]
    public async Task Generate_WhenUserPicksBelowCapacity_SavesThatCount()
    {
        using var host = new Host(QuizContentFixtures.ManyQuestionsQuiz(QuizLimits.MaxQuestionsPerQuiz - 2));
        host.Preferences.Stored = new GenerationPreferences { AdditionalQuestionCount = 10 };
        await host.ViewModel.LoadAsync();
        host.ViewModel.QuestionCount = 1;
        host.ViewModel.GenerateOverride = (_, _, _) =>
            Task.FromResult(new GeneratedQuestionsResult([], 1));

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(host.Preferences.Stored.AdditionalQuestionCount, Is.EqualTo(1));
    }

    [Test]
    public void HeaderSummary_UsesTitleAndQuestionCount()
    {
        using var empty = new Host(QuizContentFixtures.EmptyQuiz("  "));
        Assert.That(empty.ViewModel.HeaderSummary, Is.EqualTo("«Без названия» · пока нет вопросов"));

        using var named = new Host(QuizContentFixtures.SingleChoiceQuiz(title: "Дроби"));
        Assert.That(named.ViewModel.HeaderSummary, Is.EqualTo("«Дроби» · сейчас 1 вопрос"));
    }

    private sealed class Host : IDisposable
    {
        private readonly ServiceProvider _provider;

        public Host(QuizContent existingQuiz, int existingAttemptCount = 0)
        {
            Preferences = new FakeGenerationPreferencesStore();
            var services = new ServiceCollection();
            services.AddScoped<IGenerationPreferencesStore>(_ => Preferences);
            _provider = services.BuildServiceProvider();

            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            ViewModel = new GenerateQuestionsViewModel(Shell, existingQuiz, existingAttemptCount);
        }

        public FakeGenerationPreferencesStore Preferences { get; }

        public MainViewModel Shell { get; }

        public GenerateQuestionsViewModel ViewModel { get; }

        public void Dispose() => _provider.Dispose();
    }
}
