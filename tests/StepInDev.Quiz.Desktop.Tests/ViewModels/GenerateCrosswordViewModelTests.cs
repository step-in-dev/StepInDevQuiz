using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class GenerateCrosswordViewModelTests
{
    [Test]
    public async Task LoadAsync_AppliesStoredFolderWordCountAndWordsPrompt()
    {
        using var host = new Host();
        host.Preferences.Stored = new GenerationPreferences(
            "/materials",
            CrosswordWordCount: 14,
            QuizPrompt: "дроби",
            CrosswordWordsPrompt: "информатика",
            CrosswordCluesPrompt: "5 класс");

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.MaterialsFolderPath, Is.EqualTo("/materials"));
        Assert.That(host.ViewModel.WordCount, Is.EqualTo(14));
        Assert.That(host.ViewModel.Prompt, Is.EqualTo("информатика"));
    }

    [Test]
    public async Task LoadAsync_CluesOnly_AppliesCluesPrompt()
    {
        using var host = new Host(
            CrosswordGenerationMode.CluesOnly,
            wordsNeedingClue: ["ПРОЦЕССОР"]);
        host.Preferences.Stored = new GenerationPreferences(
            "/materials",
            CrosswordWordsPrompt: "информатика",
            CrosswordCluesPrompt: "5 класс");

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.Prompt, Is.EqualTo("5 класс"));
        Assert.That(host.ViewModel.MaterialsFolderPath, Is.EqualTo("/materials"));
    }

    [Test]
    public void WordsAndClues_RequiresPrompt()
    {
        using var host = new Host();

        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.False);

        host.ViewModel.Prompt = "Информатика";

        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.True);
        Assert.That(host.ViewModel.ShowReplaceWarning, Is.False);
    }

    [Test]
    public void WordsAndClues_WithExistingText_ShowsReplaceWarning()
    {
        using var host = new Host(CrosswordGenerationMode.WordsAndClues, hasExistingText: true);

        Assert.That(host.ViewModel.ShowReplaceWarning, Is.True);
        Assert.That(host.ViewModel.WindowTitle, Is.EqualTo("Сгенерировать слова и описания"));
    }

    [Test]
    public void CluesOnly_AllowsEmptyPrompt()
    {
        using var host = new Host(
            CrosswordGenerationMode.CluesOnly,
            wordsNeedingClue: ["ПРОЦЕССОР"]);

        Assert.That(host.ViewModel.GenerateCommand.CanExecute(null), Is.True);
        Assert.That(host.ViewModel.ShowReplaceWarning, Is.False);
        Assert.That(host.ViewModel.IsWordsAndCluesMode, Is.False);
        Assert.That(host.ViewModel.CluesSummary, Does.Contain("1"));
        Assert.That(host.ViewModel.WindowTitle, Is.EqualTo("Сгенерировать описания"));
    }

    [Test]
    public async Task Generate_WordsAndClues_SavesCountPromptAndReturnsResult()
    {
        using var host = new Host();
        host.Preferences.Stored = new GenerationPreferences(
            "/old",
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.OpenText,
            7,
            AssignPoints: false,
            CrosswordCluesPrompt: "5 класс");
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Информатика";
        host.ViewModel.WordCount = 4;
        host.ViewModel.MaterialsFolderPath = "/materials";
        CrosswordWordsGenerationRequest? captured = null;
        host.ViewModel.GenerateWordsOverride = (request, _, _) =>
        {
            captured = request;
            return Task.FromResult(new GeneratedCrosswordWords(
                "Компьютер",
                [new CrosswordEntry("КОТ", "животное")]));
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.WordCount, Is.EqualTo(4));
        Assert.That(captured.Prompt, Is.EqualTo("Информатика"));
        Assert.That(host.ViewModel.Result, Is.Not.Null);
        Assert.That(host.ViewModel.Result!.Title, Is.EqualTo("Компьютер"));
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.CrosswordWordCount, Is.EqualTo(4));
        Assert.That(host.Preferences.Stored.CrosswordWordsPrompt, Is.EqualTo("Информатика"));
        Assert.That(host.Preferences.Stored.MaterialsFolderPath, Is.EqualTo("/materials"));
        Assert.That(host.Preferences.Stored.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(7));
        Assert.That(host.Preferences.Stored.CrosswordCluesPrompt, Is.EqualTo("5 класс"));
    }

    [Test]
    public async Task Generate_WhenWordCountCleared_SendsDefault()
    {
        using var host = new Host();
        host.ViewModel.CloseRequested = () => { };
        host.ViewModel.Prompt = "Тема";
        host.ViewModel.WordCount = null;
        CrosswordWordsGenerationRequest? captured = null;
        host.ViewModel.GenerateWordsOverride = (request, _, _) =>
        {
            captured = request;
            return Task.FromResult(new GeneratedCrosswordWords("Т", []));
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(captured!.WordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
        Assert.That(
            host.Preferences.Stored.CrosswordWordCount,
            Is.EqualTo(CrosswordLlmService.DefaultWordCount));
    }

    [Test]
    public async Task Generate_CluesOnly_SavesCluesPromptWithoutWordCount()
    {
        using var host = new Host(
            CrosswordGenerationMode.CluesOnly,
            wordsNeedingClue: ["ПРОЦЕССОР"],
            filledEntries: [new CrosswordEntry("КОТ", "животное")]);
        host.Preferences.Stored = new GenerationPreferences(
            "/old",
            CrosswordWordCount: 14,
            CrosswordWordsPrompt: "информатика");
        host.ViewModel.CloseRequested = () => { };
        host.ViewModel.Prompt = "5 класс";
        host.ViewModel.MaterialsFolderPath = "/materials";
        CrosswordCluesGenerationRequest? captured = null;
        host.ViewModel.GenerateCluesOverride = (request, _, _) =>
        {
            captured = request;
            return Task.FromResult<IReadOnlyList<CrosswordEntry>>(
                [new CrosswordEntry("ПРОЦЕССОР", "микросхема")]);
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.Words, Has.Count.EqualTo(1));
        Assert.That(captured.Words[0], Is.EqualTo("ПРОЦЕССОР"));
        Assert.That(captured.ExistingEntries, Has.Count.EqualTo(1));
        Assert.That(captured.Prompt, Is.EqualTo("5 класс"));
        Assert.That(host.ViewModel.Result!.Title, Is.Empty);
        Assert.That(host.ViewModel.Result.Entries[0].Clue, Is.EqualTo("микросхема"));
        Assert.That(host.Preferences.Stored.CrosswordCluesPrompt, Is.EqualTo("5 класс"));
        Assert.That(host.Preferences.Stored.MaterialsFolderPath, Is.EqualTo("/materials"));
        Assert.That(host.Preferences.Stored.CrosswordWordCount, Is.EqualTo(14));
        Assert.That(host.Preferences.Stored.CrosswordWordsPrompt, Is.EqualTo("информатика"));
    }

    [Test]
    public async Task Generate_OnError_SavesAndStaysOpen()
    {
        using var host = new Host();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Тема";
        host.ViewModel.GenerateWordsOverride = (_, _, _) =>
            throw new QuizGenerationException("Нет ключа");

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("Нет ключа"));
        Assert.That(host.ViewModel.Result, Is.Null);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.CrosswordWordsPrompt, Is.EqualTo("Тема"));
    }

    [Test]
    public async Task Generate_WhenPreferencesSaveFails_DoesNotCallLlm()
    {
        using var host = new Host();
        var closed = 0;
        var generated = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Тема";
        host.Preferences.SaveException = new IOException("диск");
        host.ViewModel.GenerateWordsOverride = (_, _, _) =>
        {
            generated++;
            return Task.FromResult(new GeneratedCrosswordWords(
                "Т",
                [new CrosswordEntry("КОТ", "животное")]));
        };

        await host.ViewModel.GenerateCommand.ExecuteAsync(null);

        Assert.That(generated, Is.EqualTo(0));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.Result, Is.Null);
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Does.Contain("диск"));
    }

    [Test]
    public async Task RequestCloseAsync_WhenBusy_CancelsWithoutSecondSave()
    {
        using var host = new Host();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Тема";
        var generateStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.GenerateWordsOverride = async (_, _, cancellationToken) =>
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

            return new GeneratedCrosswordWords("Т", []);
        };

        var generate = host.ViewModel.GenerateCommand.ExecuteAsync(null);
        await generateStarted.Task;

        await host.ViewModel.RequestCloseAsync();

        Assert.That(host.ViewModel.Status, Is.EqualTo("Отмена…"));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));

        allowFinish.TrySetResult();
        await generate;

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.ViewModel.Result, Is.Null);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.CrosswordWordsPrompt, Is.EqualTo("Тема"));
    }

    [Test]
    public async Task RequestCloseAsync_WhenIdle_ClosesWithoutSaving()
    {
        using var host = new Host();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Тема";
        host.ViewModel.WordCount = 8;

        await host.ViewModel.RequestCloseAsync();

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task CancelCommand_WhenIdle_ClosesWithoutSaving()
    {
        using var host = new Host();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Тема";

        await host.ViewModel.CancelCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public void ShouldCancelWindowClose_WhenIdle_AllowsCloseWithoutInvokingCloseRequested()
    {
        using var host = new Host();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Prompt = "Тема";

        Assert.That(host.ViewModel.ShouldCancelWindowClose(), Is.False);
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task BrowseMaterialsFolder_DoesNotSave()
    {
        using var host = new Host();
        host.ViewModel.PickFolderAsync = () => Task.FromResult<string?>("/lessons");

        await host.ViewModel.BrowseMaterialsFolderCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.MaterialsFolderPath, Is.EqualTo("/lessons"));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task ClearMaterialsFolder_DoesNotSave()
    {
        using var host = new Host();
        host.Preferences.Stored = new GenerationPreferences(
            "/old",
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.OpenText,
            7,
            AssignPoints: false,
            CrosswordWordCount: 14);
        host.ViewModel.MaterialsFolderPath = "/old";
        host.ViewModel.WordCount = 14;

        await host.ViewModel.ClearMaterialsFolderCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.MaterialsFolderPath, Is.Empty);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
        Assert.That(host.Preferences.Stored.MaterialsFolderPath, Is.EqualTo("/old"));
        Assert.That(host.Preferences.Stored.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(7));
        Assert.That(host.Preferences.Stored.CrosswordWordCount, Is.EqualTo(14));
    }

    [Test]
    public async Task OpenSettings_InvokesCallback()
    {
        using var host = new Host();
        var opened = 0;
        host.ViewModel.ShowSettingsAsync = () =>
        {
            opened++;
            return Task.CompletedTask;
        };

        await host.ViewModel.OpenSettingsCommand.ExecuteAsync(null);

        Assert.That(opened, Is.EqualTo(1));
    }

    [Test]
    public async Task Generate_StartsElapsedClockAndStopsOnSuccess()
    {
        using var host = new Host();
        var time = new FakeTimeProvider();
        host.ViewModel.SetTimeProvider(time);
        host.ViewModel.CloseRequested = () => { };
        host.ViewModel.Prompt = "Тема";
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.GenerateWordsOverride = async (_, _, _) =>
        {
            started.TrySetResult();
            await allowFinish.Task;
            return new GeneratedCrosswordWords("Т", []);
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

    private sealed class Host : IDisposable
    {
        private readonly ServiceProvider _provider;

        public Host(
            CrosswordGenerationMode mode = CrosswordGenerationMode.WordsAndClues,
            bool hasExistingText = false,
            IReadOnlyList<string>? wordsNeedingClue = null,
            IReadOnlyList<CrosswordEntry>? filledEntries = null)
        {
            Preferences = new FakeGenerationPreferencesStore();
            var services = new ServiceCollection();
            services.AddScoped<IGenerationPreferencesStore>(_ => Preferences);
            _provider = services.BuildServiceProvider();

            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            ViewModel = new GenerateCrosswordViewModel(
                Shell,
                mode,
                hasExistingText,
                wordsNeedingClue,
                filledEntries);
        }

        public FakeGenerationPreferencesStore Preferences { get; }

        public MainViewModel Shell { get; }

        public GenerateCrosswordViewModel ViewModel { get; }

        public void Dispose() => _provider.Dispose();
    }
}
