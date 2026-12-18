using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class GenerateQuizViewModelTests
{
    [Test]
    public void ApplyPreferences_UndefinedDifficulty_UsesDefaultAndKeepsOtherFields()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.ApplyPreferences(new GenerationPreferences(
            (QuizGenerationDifficulty)99,
            QuizGenerationQuestionTypes.OpenText,
            5,
            AssignPoints: false,
            QuizPrompt: "  дроби  ") { QuizMaterials = [MaterialSelection.Folder("/lessons/year7")] });

        Assert.That(
            host.ViewModel.SelectedDifficultyOption.Value,
            Is.EqualTo(QuizGenerationService.DefaultDifficulty));
        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons/year7") }));
        Assert.That(host.ViewModel.IncludeOpenText, Is.True);
        Assert.That(host.ViewModel.IncludeSingleChoice, Is.False);
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(5));
        Assert.That(host.ViewModel.AssignPoints, Is.False);
        Assert.That(host.ViewModel.Prompt, Is.EqualTo("дроби"));
    }

    [Test]
    public void ApplyPreferences_QuestionTypesNone_UsesAllTypes()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.ApplyPreferences(new GenerationPreferences(
            QuestionTypes: QuizGenerationQuestionTypes.None));

        Assert.That(host.ViewModel.IncludeSingleChoice, Is.True);
        Assert.That(host.ViewModel.IncludeMultipleChoice, Is.True);
        Assert.That(host.ViewModel.IncludeOpenText, Is.True);
        Assert.That(host.ViewModel.IncludeOrder, Is.True);
        Assert.That(host.ViewModel.IncludeMatching, Is.True);
    }

    [Test]
    public async Task LoadAsync_AppliesStoredPreferences()
    {
        using var host = new GenerateQuizTestHost();
        host.Preferences.Stored = new GenerationPreferences(
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.Matching,
            7,
            AssignPoints: false,
            CrosswordWordCount: 14,
            QuizPrompt: "Эквивалентные дроби",
            CrosswordWordsPrompt: "информатика") { QuizMaterials = [MaterialSelection.Folder("/materials")] };

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/materials") }));
        Assert.That(host.ViewModel.SelectedDifficultyOption.Value, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.ViewModel.IncludeSingleChoice, Is.True);
        Assert.That(host.ViewModel.IncludeMatching, Is.True);
        Assert.That(host.ViewModel.IncludeMultipleChoice, Is.False);
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(7));
        Assert.That(host.ViewModel.AssignPoints, Is.False);
        Assert.That(host.ViewModel.Prompt, Is.EqualTo("Эквивалентные дроби"));
    }

    [Test]
    public void QuestionCount_WhenCleared_StaysNullUntilResolved()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.QuestionCount = 7;

        host.ViewModel.QuestionCount = null;

        Assert.That(host.ViewModel.QuestionCount, Is.Null);
    }

    [Test]
    public async Task Generate_WhenQuestionCountCleared_SendsDefaultCount()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.ViewModel.QuestionCount = null;
        QuizGenerationRequest? captured = null;
        host.ViewModel.GenerateOverride = (request, _, _) =>
        {
            captured = request;
            return Task.CompletedTask;
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
    }

    [Test]
    public void RemoveMaterialChip_DoesNotSave()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/old")]);
        host.ViewModel.SelectedDifficultyOption = host.ViewModel.DifficultyOptions
            .First(option => option.Value == QuizGenerationDifficulty.Easy);
        host.ViewModel.IncludeSingleChoice = true;
        host.ViewModel.IncludeMultipleChoice = false;
        host.ViewModel.IncludeOpenText = false;
        host.ViewModel.IncludeOrder = false;
        host.ViewModel.IncludeMatching = false;
        host.ViewModel.QuestionCount = 4;
        host.ViewModel.AssignPoints = false;

        host.ViewModel.Materials.RemoveChipCommand.Execute(host.ViewModel.Materials.SelectedChips[0]);

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.Empty);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task AddMaterialFolder_DoesNotSave()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.Materials.SetSelections([]);
        host.ViewModel.Materials.PickFolderAsync = () => Task.FromResult<string?>("/lessons");

        await host.ViewModel.Materials.AddFolderCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons") }));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public void RequestClose_WhenIdle_ClosesWithoutSaving()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.SelectedDifficultyOption = host.ViewModel.DifficultyOptions
            .First(option => option.Value == QuizGenerationDifficulty.Challenge);
        host.ViewModel.QuestionCount = 8;
        host.ViewModel.AssignPoints = false;
        host.ViewModel.Prompt = "дроби";

        host.ViewModel.RequestClose();

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public void CancelCommand_WhenIdle_ClosesWithoutSaving()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.IncludeMultipleChoice = false;
        host.ViewModel.Prompt = "дроби";

        host.ViewModel.CancelCommand.Execute(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public void RequestClose_WhenAlreadyClosing_IgnoresSecondClose()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;

        host.ViewModel.RequestClose();
        host.ViewModel.RequestClose();

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.ShouldCancelWindowClose(), Is.False);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task RequestClose_WhenBusy_CancelsWithoutClosingImmediately()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        var generateStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.GenerateOverride = async (_, _, cancellationToken) =>
        {
            generateStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            finally
            {
                await allowFinish.Task;
            }
        };

        var generate = host.ViewModel.GenerateCommand.ExecuteAsync(null);
        await generateStarted.Task;

        host.ViewModel.RequestClose();

        Assert.That(host.ViewModel.Status, Is.EqualTo("Отмена…"));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));

        allowFinish.TrySetResult();
        await generate;

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.ViewModel.IsBusy, Is.False);
    }

    [Test]
    public async Task Generate_WhenSaveFails_DoesNotCallLlmAndStaysOpen()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        var generated = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.Preferences.SaveException = new IOException("disk full");
        host.ViewModel.GenerateOverride = (_, _, _) =>
        {
            generated++;
            return Task.CompletedTask;
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(generated, Is.EqualTo(0));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("disk full"));
        Assert.That(host.ViewModel.IsBusy, Is.False);
    }

    [Test]
    public async Task Generate_WhenSaveFails_CancelStillCloses()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.Preferences.SaveException = new IOException("disk full");

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);
        host.ViewModel.CancelCommand.Execute(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
    }

    [Test]
    public async Task Generate_WhenSucceeds_SavesPreferencesAndCloses()
    {
        using var host = new GenerateQuizTestHost();
        host.Preferences.Stored = new GenerationPreferences(
            CrosswordWordCount: 14,
            CrosswordWordsPrompt: "информатика",
            CrosswordCluesPrompt: "5 класс");
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.ViewModel.QuestionCount = 6;
        host.ViewModel.AssignPoints = false;
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/lessons")]);
        host.ViewModel.GenerateOverride = (_, _, _) => Task.CompletedTask;

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(6));
        Assert.That(host.Preferences.Stored.AssignPoints, Is.False);
        Assert.That(host.Preferences.Stored.QuizPrompt, Is.EqualTo("Fractions"));
        Assert.That(host.Preferences.Stored.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons") }));
        Assert.That(host.Preferences.Stored.CrosswordWordCount, Is.EqualTo(14));
        Assert.That(host.Preferences.Stored.CrosswordWordsPrompt, Is.EqualTo("информатика"));
        Assert.That(host.Preferences.Stored.CrosswordCluesPrompt, Is.EqualTo("5 класс"));
    }

    [Test]
    public async Task Generate_OnError_SavesPreferencesAndStaysOpen()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.ViewModel.QuestionCount = 6;
        host.ViewModel.GenerateOverride = (_, _, _) =>
            throw new QuizGenerationException("Сбой");

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("Сбой"));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuizPrompt, Is.EqualTo("Fractions"));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(6));
    }

    [Test]
    public void ShouldCancelWindowClose_WhenIdle_AllowsCloseWithoutInvokingCloseRequested()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "дроби";

        Assert.That(host.ViewModel.ShouldCancelWindowClose(), Is.False);
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task ShouldCancelWindowClose_WhenBusy_BlocksCloseAndCancelsGeneration()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        var generateStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.GenerateOverride = async (_, _, cancellationToken) =>
        {
            generateStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            finally
            {
                await allowFinish.Task;
            }
        };

        var generate = host.ViewModel.GenerateCommand.ExecuteAsync(null);
        await generateStarted.Task;

        Assert.That(host.ViewModel.ShouldCancelWindowClose(), Is.True);
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.Status, Is.EqualTo("Отмена…"));

        allowFinish.TrySetResult();
        await generate;

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
    }

    [Test]
    public async Task Generate_StartsElapsedClockAndStopsOnSuccess()
    {
        using var host = new GenerateQuizTestHost();
        var time = new FakeTimeProvider();
        host.ViewModel.SetTimeProvider(time);
        host.ViewModel.Prompt = "Fractions";
        host.ViewModel.CloseRequested = () => { };
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.GenerateOverride = async (_, _, _) =>
        {
            started.TrySetResult();
            await allowFinish.Task;
        };

        var generate = host.ViewModel.GenerateCommand.ExecuteAsync(null);
        await started.Task;

        Assert.That(host.ViewModel.IsBusy, Is.True);
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo("0:00"));
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo("0:01"));

        allowFinish.TrySetResult();
        await generate;

        Assert.That(host.ViewModel.IsBusy, Is.False);
        var frozen = host.ViewModel.Elapsed.Text;
        time.Advance(TimeSpan.FromSeconds(5));
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo(frozen));
    }

    [Test]
    public async Task Generate_StopsElapsedClockOnFailure()
    {
        using var host = new GenerateQuizTestHost();
        var time = new FakeTimeProvider();
        host.ViewModel.SetTimeProvider(time);
        host.ViewModel.Prompt = "Fractions";
        host.ViewModel.GenerateOverride = async (_, _, _) =>
        {
            await Task.Yield();
            throw new QuizGenerationException("Сбой");
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.IsBusy, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        var frozen = host.ViewModel.Elapsed.Text;
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo(frozen));
    }

    private sealed class GenerateQuizTestHost : IDisposable
    {
        private readonly ServiceProvider _provider;

        public GenerateQuizTestHost()
        {
            Preferences = new FakeGenerationPreferencesStore();
            var services = new ServiceCollection();
            services.AddScoped<IGenerationPreferencesStore>(_ => Preferences);
            services.AddScoped<IQuizService>(_ => new FakeQuizService());
            services.AddScoped<IQuizFolderService>(_ => new FakeQuizFolderService());
            _provider = services.BuildServiceProvider();

            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            ViewModel = new GenerateQuizViewModel(Shell);
        }

        public FakeGenerationPreferencesStore Preferences { get; }

        public MainViewModel Shell { get; }

        public GenerateQuizViewModel ViewModel { get; }

        public void Dispose() => _provider.Dispose();
    }
}
