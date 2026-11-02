using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using StepInDev.Quiz.Application.Quizzes;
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
            "/lessons/year7",
            (QuizGenerationDifficulty)99,
            QuizGenerationQuestionTypes.OpenText,
            5,
            AssignPoints: false));

        Assert.That(
            host.ViewModel.SelectedDifficultyOption.Value,
            Is.EqualTo(QuizGenerationService.DefaultDifficulty));
        Assert.That(host.ViewModel.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
        Assert.That(host.ViewModel.IncludeOpenText, Is.True);
        Assert.That(host.ViewModel.IncludeSingleChoice, Is.False);
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(5));
        Assert.That(host.ViewModel.AssignPoints, Is.False);
    }

    [Test]
    public void ApplyPreferences_QuestionTypesNone_UsesAllTypes()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.ApplyPreferences(new GenerationPreferences(
            string.Empty,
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
            "/materials",
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.Matching,
            7,
            AssignPoints: false);

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.MaterialsFolderPath, Is.EqualTo("/materials"));
        Assert.That(host.ViewModel.SelectedDifficultyOption.Value, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.ViewModel.IncludeSingleChoice, Is.True);
        Assert.That(host.ViewModel.IncludeMatching, Is.True);
        Assert.That(host.ViewModel.IncludeMultipleChoice, Is.False);
        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(7));
        Assert.That(host.ViewModel.AssignPoints, Is.False);
        Assert.That(host.ViewModel.Prompt, Is.Empty);
    }

    [Test]
    public void QuestionCount_WhenCleared_SnapsToDefault()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.QuestionCount = 7;

        host.ViewModel.QuestionCount = null;

        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(
            host.ViewModel.CurrentPreferences().QuestionCount,
            Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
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

        Assert.That(host.ViewModel.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
    }

    [Test]
    public async Task ClearMaterialsFolder_SavesCurrentPreferences()
    {
        using var host = new GenerateQuizTestHost();
        host.ViewModel.MaterialsFolderPath = "/old";
        host.ViewModel.SelectedDifficultyOption = host.ViewModel.DifficultyOptions
            .First(option => option.Value == QuizGenerationDifficulty.Easy);
        host.ViewModel.IncludeSingleChoice = true;
        host.ViewModel.IncludeMultipleChoice = false;
        host.ViewModel.IncludeOpenText = false;
        host.ViewModel.IncludeOrder = false;
        host.ViewModel.IncludeMatching = false;
        host.ViewModel.QuestionCount = 4;
        host.ViewModel.AssignPoints = false;

        await host.ViewModel.ClearMaterialsFolderCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.MaterialsFolderPath, Is.Empty);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.MaterialsFolderPath, Is.Empty);
        Assert.That(host.Preferences.Stored.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Easy));
        Assert.That(host.Preferences.Stored.QuestionTypes, Is.EqualTo(QuizGenerationQuestionTypes.SingleChoice));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(4));
        Assert.That(host.Preferences.Stored.AssignPoints, Is.False);
    }

    [Test]
    public async Task ClearMaterialsFolder_WhenSaveFails_SetsStatusError()
    {
        using var host = new GenerateQuizTestHost();
        host.Preferences.SaveException = new IOException("disk full");
        host.ViewModel.MaterialsFolderPath = "/old";

        await host.ViewModel.ClearMaterialsFolderCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.MaterialsFolderPath, Is.Empty);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("disk full"));
    }

    [Test]
    public async Task RequestCloseAsync_WhenIdle_SavesPreferencesAndCloses()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.SelectedDifficultyOption = host.ViewModel.DifficultyOptions
            .First(option => option.Value == QuizGenerationDifficulty.Challenge);
        host.ViewModel.QuestionCount = 8;
        host.ViewModel.AssignPoints = false;

        await host.ViewModel.RequestCloseAsync();

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(8));
        Assert.That(host.Preferences.Stored.AssignPoints, Is.False);
    }

    [Test]
    public async Task CancelCommand_WhenIdle_SavesPreferencesAndCloses()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.IncludeMultipleChoice = false;

        await host.ViewModel.CancelCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(
            host.Preferences.Stored.QuestionTypes.HasFlag(QuizGenerationQuestionTypes.MultipleChoice),
            Is.False);
    }

    [Test]
    public async Task RequestCloseAsync_WhenSaveFails_DoesNotClose()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.Preferences.SaveException = new IOException("disk full");

        await host.ViewModel.RequestCloseAsync();

        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("disk full"));
    }

    [Test]
    public async Task RequestCloseAsync_WhileRemembering_IgnoresSecondClose()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        var saveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Preferences.BeforeSaveAsync = async () =>
        {
            saveStarted.TrySetResult();
            await allowSave.Task;
        };

        var first = host.ViewModel.RequestCloseAsync();
        await saveStarted.Task;
        await host.ViewModel.RequestCloseAsync();
        allowSave.TrySetResult();
        await first;

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task RequestCloseAsync_WhenBusy_CancelsWithoutClosingImmediately()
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

        await host.ViewModel.RequestCloseAsync();

        Assert.That(host.ViewModel.Status, Is.EqualTo("Отмена…"));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));

        allowFinish.TrySetResult();
        await generate;

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.ViewModel.IsBusy, Is.False);
    }

    [Test]
    public async Task Generate_WhenCancelled_AndSaveFails_KeepsDialogOpen()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.Preferences.SaveException = new IOException("disk full");
        var generateStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.GenerateOverride = async (_, _, cancellationToken) =>
        {
            generateStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        };

        var generate = host.ViewModel.GenerateCommand.ExecuteAsync(null);
        await generateStarted.Task;
        await host.ViewModel.RequestCloseAsync();
        await generate;

        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("disk full"));
    }

    [Test]
    public async Task Generate_WhenSucceeds_SavesPreferencesAndCloses()
    {
        using var host = new GenerateQuizTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Fractions";
        host.ViewModel.QuestionCount = 6;
        host.ViewModel.AssignPoints = false;
        host.ViewModel.GenerateOverride = (_, _, _) => Task.CompletedTask;

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(6));
        Assert.That(host.Preferences.Stored.AssignPoints, Is.False);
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
