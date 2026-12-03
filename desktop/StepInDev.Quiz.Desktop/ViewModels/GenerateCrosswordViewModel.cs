using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public enum CrosswordGenerationMode
{
    WordsAndClues,
    CluesOnly
}

public partial class GenerateCrosswordViewModel : LlmGenerationDialogViewModel
{
    public GenerateCrosswordViewModel(
        MainViewModel shell,
        CrosswordGenerationMode mode,
        bool hasExistingText = false,
        IReadOnlyList<string>? wordsNeedingClue = null,
        IReadOnlyList<CrosswordEntry>? filledEntries = null)
        : base(shell)
    {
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

    internal Func<CrosswordWordsGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task<GeneratedCrosswordWords>>? GenerateWordsOverride { get; set; }

    internal Func<CrosswordCluesGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task<IReadOnlyList<CrosswordEntry>>>? GenerateCluesOverride { get; set; }

    public GeneratedCrosswordWords? Result { get; private set; }

    public async Task LoadAsync() =>
        await LoadPreferencesAsync(preferences =>
        {
            MaterialsFolderPath = preferences.MaterialsFolderPath;
            WordCount = preferences.CrosswordWordCount;
            Prompt = IsWordsAndCluesMode
                ? preferences.CrosswordWordsPrompt
                : preferences.CrosswordCluesPrompt;
        });

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial decimal? WordCount { get; set; } = CrosswordLlmService.DefaultWordCount;

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private Task GenerateAsync() =>
        RunOperationAsync(
            IsWordsAndCluesMode ? "Генерация слов и описаний…" : "Генерация описаний…",
            async (toolProgress, cancellationToken) =>
            {
                if (!await RememberPreferencesAsync(current => IsWordsAndCluesMode
                    ? current with
                    {
                        MaterialsFolderPath = MaterialsFolderPath,
                        CrosswordWordCount = ResolvedWordCount(),
                        CrosswordWordsPrompt = Prompt
                    }
                    : current with
                    {
                        MaterialsFolderPath = MaterialsFolderPath,
                        CrosswordCluesPrompt = Prompt
                    }))
                {
                    return false;
                }

                if (IsWordsAndCluesMode)
                {
                    var request = new CrosswordWordsGenerationRequest(
                        Prompt,
                        ResolvedWordCount(),
                        MaterialsFolderOrNull);
                    Result = GenerateWordsOverride is not null
                        ? await GenerateWordsOverride(request, toolProgress, cancellationToken)
                        : await Shell.GenerateCrosswordWordsAsync(request, toolProgress, cancellationToken);
                }
                else
                {
                    var request = new CrosswordCluesGenerationRequest(
                        WordsNeedingClue,
                        FilledEntries,
                        Prompt,
                        MaterialsFolderOrNull);
                    var clues = GenerateCluesOverride is not null
                        ? await GenerateCluesOverride(request, toolProgress, cancellationToken)
                        : await Shell.GenerateCrosswordCluesAsync(request, toolProgress, cancellationToken);
                    Result = new GeneratedCrosswordWords(string.Empty, clues);
                }

                return true;
            });

    private int ResolvedWordCount() =>
        CrosswordLlmService.ClampWordCount(WordCount is null ? 0 : (int)WordCount.Value);

    protected override void NotifyBusyDependentCommands() => GenerateCommand.NotifyCanExecuteChanged();

    private bool CanGenerate() =>
        !IsBusy && (Mode == CrosswordGenerationMode.CluesOnly || !string.IsNullOrWhiteSpace(Prompt));
}
