using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record GenerationDifficultyOption(QuizGenerationDifficulty Value, string Label);

public partial class GenerateQuizViewModel : ViewModelBase, ILlmGenerationProgress
{
    private readonly MainViewModel _shell;
    private CancellationTokenSource? _generateCts;
    private bool _closeInProgress;
    private int _crosswordWordCount = CrosswordLlmService.DefaultWordCount;

    public GenerateQuizViewModel(MainViewModel shell)
    {
        _shell = shell;
        SelectedDifficultyOption = DifficultyOptions.First(option => option.Value == QuizGenerationService.DefaultDifficulty);
    }

    public Action? CloseRequested { get; set; }

    public Func<Task<string?>>? PickFolderAsync { get; set; }

    public Func<Task>? ShowSettingsAsync { get; set; }

    internal bool AllowClose { get; private set; }

    internal Func<QuizGenerationRequest, IProgress<LlmToolActivity>?, CancellationToken, Task>? GenerateOverride { get; set; }

    public async Task LoadAsync()
    {
        try
        {
            var preferences = await _shell.Services.For<IGenerationPreferencesStore>().UseAsync(
                store => store.Load(CancellationToken.None));
            ApplyPreferences(preferences);
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
        }
    }

    public IReadOnlyList<GenerationDifficultyOption> DifficultyOptions { get; } =
    [
        new(QuizGenerationDifficulty.Easy, "Лёгкая"),
        new(QuizGenerationDifficulty.OnLevel, "Средняя"),
        new(QuizGenerationDifficulty.Challenge, "Повышенная")
    ];

    public string SelectedTypesSummary
    {
        get
        {
            var labels = new List<string>(5);
            if (IncludeSingleChoice)
            {
                labels.Add("Один вариант");
            }

            if (IncludeMultipleChoice)
            {
                labels.Add("Несколько вариантов");
            }

            if (IncludeOpenText)
            {
                labels.Add("Краткий ответ");
            }

            if (IncludeOrder)
            {
                labels.Add("По порядку");
            }

            if (IncludeMatching)
            {
                labels.Add("Соответствие");
            }

            return labels.Count switch
            {
                0 => "Нет",
                5 => "Все типы",
                _ => string.Join(", ", labels)
            };
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial GenerationDifficultyOption SelectedDifficultyOption { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeSingleChoice { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeMultipleChoice { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeOpenText { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeOrder { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedTypesSummary))]
    public partial bool IncludeMatching { get; set; } = true;

    [ObservableProperty]
    public partial decimal? QuestionCount { get; set; } = QuizGenerationService.DefaultQuestionCount;

    [ObservableProperty]
    public partial bool AssignPoints { get; set; } = true;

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
        SetStatus("Генерация теста…");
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
            var request = new QuizGenerationRequest(
                Prompt,
                ResolvedQuestionCount(),
                SelectedDifficultyOption.Value,
                SelectedQuestionTypes(),
                string.IsNullOrWhiteSpace(MaterialsFolderPath) ? null : MaterialsFolderPath.Trim(),
                AssignPoints);
            if (GenerateOverride is not null)
            {
                await GenerateOverride(request, toolProgress, cts.Token);
            }
            else
            {
                await _shell.GenerateQuizAndOpenAsync(request, toolProgress, cts.Token);
            }

            await CloseAfterRememberingAsync();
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
            await _shell.Services.For<IGenerationPreferencesStore>().UseAsync(store =>
                store.Save(CurrentPreferences(), CancellationToken.None));
            return true;
        }
        catch (Exception ex)
        {
            SetStatus(ExceptionText.Format(ex), isError: true);
            return false;
        }
    }

    internal GenerationPreferences CurrentPreferences() =>
        new(
            MaterialsFolderPath,
            SelectedDifficultyOption.Value,
            SelectedQuestionTypes(),
            ResolvedQuestionCount(),
            AssignPoints,
            _crosswordWordCount);

    // NumericUpDown clears to null while editing; treat that as the default count.
    private int ResolvedQuestionCount() =>
        QuizGenerationService.ClampQuestionCount(QuestionCount is null ? 0 : (int)QuestionCount.Value);

    internal void ApplyPreferences(GenerationPreferences preferences)
    {
        var normalized = preferences.Normalized();
        MaterialsFolderPath = normalized.MaterialsFolderPath;
        SelectedDifficultyOption = DifficultyOptions.FirstOrDefault(option => option.Value == normalized.Difficulty)
            ?? DifficultyOptions.First(option => option.Value == QuizGenerationService.DefaultDifficulty);
        QuestionCount = normalized.QuestionCount;
        AssignPoints = normalized.AssignPoints;
        _crosswordWordCount = normalized.CrosswordWordCount;
        ApplyQuestionTypes(normalized.QuestionTypes);
    }

    private void ApplyQuestionTypes(QuizGenerationQuestionTypes types)
    {
        var selected = types == QuizGenerationQuestionTypes.None
            ? QuizGenerationService.DefaultQuestionTypes
            : types;
        IncludeSingleChoice = selected.HasFlag(QuizGenerationQuestionTypes.SingleChoice);
        IncludeMultipleChoice = selected.HasFlag(QuizGenerationQuestionTypes.MultipleChoice);
        IncludeOpenText = selected.HasFlag(QuizGenerationQuestionTypes.OpenText);
        IncludeOrder = selected.HasFlag(QuizGenerationQuestionTypes.Order);
        IncludeMatching = selected.HasFlag(QuizGenerationQuestionTypes.Matching);
    }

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

    private async Task CloseAfterRememberingAsync()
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
        !IsBusy
        && !string.IsNullOrWhiteSpace(Prompt)
        && SelectedQuestionTypes() != QuizGenerationQuestionTypes.None;

    private bool CanOpenSettings() => !IsBusy;

    private QuizGenerationQuestionTypes SelectedQuestionTypes()
    {
        var types = QuizGenerationQuestionTypes.None;
        if (IncludeSingleChoice)
        {
            types |= QuizGenerationQuestionTypes.SingleChoice;
        }

        if (IncludeMultipleChoice)
        {
            types |= QuizGenerationQuestionTypes.MultipleChoice;
        }

        if (IncludeOpenText)
        {
            types |= QuizGenerationQuestionTypes.OpenText;
        }

        if (IncludeOrder)
        {
            types |= QuizGenerationQuestionTypes.Order;
        }

        if (IncludeMatching)
        {
            types |= QuizGenerationQuestionTypes.Matching;
        }

        return types;
    }

    private bool CanBrowseMaterialsFolder() => !IsBusy;
}
