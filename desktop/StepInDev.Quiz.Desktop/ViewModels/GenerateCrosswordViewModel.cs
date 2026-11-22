using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public enum CrosswordGenerationMode
{
    WordsAndClues,
    CluesOnly
}

public partial class GenerateCrosswordViewModel : ViewModelBase, ILlmGenerationProgress
{
    private readonly MainViewModel _shell;
    private CancellationTokenSource? _generateCts;
    private bool _closeInProgress;

    public GenerateCrosswordViewModel(
        MainViewModel shell,
        CrosswordGenerationMode mode,
        bool hasExistingText = false,
        IReadOnlyList<string>? wordsNeedingClue = null,
        IReadOnlyList<CrosswordEntry>? filledEntries = null)
    {
        _shell = shell;
        Mode = mode;
        HasExistingText = hasExistingText;
        WordsNeedingClue = wordsNeedingClue ?? [];
        FilledEntries = filledEntries ?? [];
    }

    public CrosswordGenerationMode Mode { get; }

    public bool IsWordsAndCluesMode => Mode == CrosswordGenerationMode.WordsAndClues;

    public bool ShowReplaceWarning => IsWordsAndCluesMode && HasExistingText;

    public bool HasExistingText { get; }

    public IReadOnlyList<string> WordsNeedingClue { get; }

    public IReadOnlyList<CrosswordEntry> FilledEntries { get; }

    public string WindowTitle => IsWordsAndCluesMode
        ? "Сгенерировать слова и описания"
        : "Сгенерировать описания";

    public string PromptPlaceholder => IsWordsAndCluesMode
        ? "Тема, класс или акцент: например информатика, 5 класс"
        : "Необязательно: класс, тема или стиль описаний";

    public string CluesSummary =>
        $"Будут сгенерированы описания для {WordsNeedingClue.Count} слов без описания.";

    public Action? CloseRequested { get; set; }

    public Func<Task<string?>>? PickFolderAsync { get; set; }

    public Func<Task>? ShowSettingsAsync { get; set; }

    internal bool AllowClose { get; private set; }

    internal Func<CrosswordWordsGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task<GeneratedCrosswordWords>>? GenerateWordsOverride { get; set; }

    internal Func<CrosswordCluesGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task<IReadOnlyList<CrosswordEntry>>>? GenerateCluesOverride { get; set; }

    public GeneratedCrosswordWords? Result { get; private set; }

    public async Task LoadAsync()
    {
        try
        {
            var preferences = await _shell.Services.For<IGenerationPreferencesStore>().UseAsync(
                store => store.Load(CancellationToken.None));
            var normalized = preferences.Normalized();
            MaterialsFolderPath = normalized.MaterialsFolderPath;
            WordCount = normalized.CrosswordWordCount;
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial decimal? WordCount { get; set; } = CrosswordLlmService.DefaultWordCount;

    [ObservableProperty]
    public partial string MaterialsFolderPath { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyCanExecuteChangedFor(nameof(BrowseMaterialsFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearMaterialsFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenSettingsCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsStatusError { get; set; }

    [ObservableProperty]
    public partial string CurrentActivity { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentToolCall { get; set; } = string.Empty;

    public ElapsedClock Elapsed { get; private set; } = new();

    internal void SetTimeProvider(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        Elapsed = new ElapsedClock(timeProvider);
    }

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateAsync()
    {
        IsBusy = true;
        SetStatus(IsWordsAndCluesMode ? "Генерация слов и описаний…" : "Генерация описаний…");
        CurrentActivity = string.Empty;
        CurrentToolCall = string.Empty;
        Elapsed.Start();
        using var cts = new CancellationTokenSource();
        _generateCts = cts;
        var toolProgress = new Progress<LlmToolActivity>(activity =>
            GenerationProgressBinder.Apply(
                activity,
                text => CurrentActivity = text,
                text => CurrentToolCall = text));
        try
        {
            GeneratedCrosswordWords generated;
            if (IsWordsAndCluesMode)
            {
                var request = new CrosswordWordsGenerationRequest(
                    Prompt,
                    ResolvedWordCount(),
                    string.IsNullOrWhiteSpace(MaterialsFolderPath) ? null : MaterialsFolderPath.Trim());
                generated = GenerateWordsOverride is not null
                    ? await GenerateWordsOverride(request, toolProgress, cts.Token)
                    : await _shell.GenerateCrosswordWordsAsync(request, toolProgress, cts.Token);
            }
            else
            {
                var request = new CrosswordCluesGenerationRequest(
                    WordsNeedingClue,
                    FilledEntries,
                    Prompt,
                    string.IsNullOrWhiteSpace(MaterialsFolderPath) ? null : MaterialsFolderPath.Trim());
                var clues = GenerateCluesOverride is not null
                    ? await GenerateCluesOverride(request, toolProgress, cts.Token)
                    : await _shell.GenerateCrosswordCluesAsync(request, toolProgress, cts.Token);
                generated = new GeneratedCrosswordWords(string.Empty, clues);
            }

            await CloseAfterRememberingAsync(generated);
        }
        catch (OperationCanceledException)
        {
            await CloseAfterRememberingAsync();
        }
        catch (Exception ex)
        {
            CurrentActivity = string.Empty;
            CurrentToolCall = string.Empty;
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
        finally
        {
            Elapsed.Stop();
            if (ReferenceEquals(_generateCts, cts))
            {
                _generateCts = null;
            }

            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowseMaterialsFolder))]
    private async Task BrowseMaterialsFolderAsync()
    {
        if (PickFolderAsync is null)
        {
            return;
        }

        var path = await PickFolderAsync();
        if (!string.IsNullOrWhiteSpace(path))
        {
            MaterialsFolderPath = path;
            await RememberPreferencesAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowseMaterialsFolder))]
    private async Task ClearMaterialsFolderAsync()
    {
        MaterialsFolderPath = string.Empty;
        await RememberPreferencesAsync();
    }

    private async Task<bool> RememberPreferencesAsync()
    {
        try
        {
            await _shell.Services.For<IGenerationPreferencesStore>().UseAsync(async store =>
            {
                var current = (await store.Load(CancellationToken.None)).Normalized();
                await store.Save(
                    current with
                    {
                        MaterialsFolderPath = MaterialsFolderPath?.Trim() ?? string.Empty,
                        CrosswordWordCount = ResolvedWordCount()
                    },
                    CancellationToken.None);
            });
            return true;
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
            return false;
        }
    }

    private int ResolvedWordCount() =>
        CrosswordLlmService.ClampWordCount(WordCount is null ? 0 : (int)WordCount.Value);

    [RelayCommand]
    private Task Cancel() => RequestCloseAsync();

    public async Task RequestCloseAsync()
    {
        if (AllowClose || _closeInProgress)
        {
            return;
        }

        if (IsBusy)
        {
            SetStatus("Отмена…");
            CurrentActivity = string.Empty;
            CurrentToolCall = string.Empty;
            if (_generateCts is not null)
            {
                await _generateCts.CancelAsync();
            }

            return;
        }

        await CloseAfterRememberingAsync();
    }

    private async Task CloseAfterRememberingAsync(GeneratedCrosswordWords? resultToCommit = null)
    {
        if (AllowClose || _closeInProgress)
        {
            return;
        }

        _closeInProgress = true;
        try
        {
            if (!await RememberPreferencesAsync())
            {
                return;
            }

            if (resultToCommit is not null)
            {
                Result = resultToCommit;
            }

            AllowClose = true;
            CloseRequested?.Invoke();
        }
        finally
        {
            if (!AllowClose)
            {
                _closeInProgress = false;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenSettings))]
    private async Task OpenSettingsAsync()
    {
        if (ShowSettingsAsync is null)
        {
            return;
        }

        try
        {
            await ShowSettingsAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    private void SetStatus(string message, bool isError = false)
    {
        Status = message;
        IsStatusError = isError;
    }

    private bool CanGenerate() =>
        !IsBusy && (Mode == CrosswordGenerationMode.CluesOnly || !string.IsNullOrWhiteSpace(Prompt));

    private bool CanOpenSettings() => !IsBusy;

    private bool CanBrowseMaterialsFolder() => !IsBusy;
}
