using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingTextEditorViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private readonly TypingWorkspaceViewModel _workspace;
    private readonly DebouncedSaveController _save;
    private bool _suppress;
    private bool _dirty;
    private int _editVersion;
    private TypingMode _persistedMode;
    private string? _integrityIssue;
    private string? _bodyBeforeNormalize;
    private bool _applyingNormalize;

    public TypingTextEditorViewModel(
        MainViewModel shell,
        TypingWorkspaceViewModel workspace,
        TypingTextDetails details)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(details);

        _shell = shell;
        _workspace = workspace;
        _save = new DebouncedSaveController(shell, workspace.NotifyError, TimeSpan.FromMilliseconds(300));
        Id = details.Id;
        BuiltInId = null;
        IsBuiltIn = false;
        Code = details.Code;
        _suppress = true;
        Title = details.Title;
        Language = details.Language;
        Body = details.Body;
        Mode = details.Mode;
        _persistedMode = details.Mode;
        AllowHints = details.AllowHints;
        _suppress = false;
        _workspace.PropertyChanged += OnWorkspacePropertyChanged;
        _workspace.AttemptsPanel.PropertyChanged += OnAttemptsPanelPropertyChanged;
        RefreshReadiness();
    }

    public TypingTextEditorViewModel(
        MainViewModel shell,
        TypingWorkspaceViewModel workspace,
        BuiltInTypingText text)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(text);

        _shell = shell;
        _workspace = workspace;
        _save = new DebouncedSaveController(shell, workspace.NotifyError, TimeSpan.FromMilliseconds(300));
        Id = Guid.Empty;
        BuiltInId = text.Id;
        IsBuiltIn = true;
        Code = text.Code;
        _suppress = true;
        Title = text.Title;
        Language = text.Language;
        Body = text.Body;
        Mode = TypingMode.Practice;
        _persistedMode = TypingMode.Practice;
        AllowHints = true;
        _suppress = false;
        RefreshReadiness();
    }

    internal Func<string, Task<bool>>? CopyTextAsync { get; set; }

    internal Func<string, Task>? OpenUriAsync { get; set; }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    internal Func<string, Task<string?>>? PickSaveTxtPathAsync { get; set; }

    internal Func<int>? GetBodyCaretIndex { get; set; }

    internal Action<int, int>? SelectBodyRange { get; set; }

    public Guid Id { get; }

    public string? BuiltInId { get; }

    public bool IsBuiltIn { get; }

    public bool IsCustom => !IsBuiltIn;

    public IReadOnlyList<TypingLanguageOption> LanguageOptions { get; } =
    [
        new(TypingLanguage.Ru, "RU"),
        new(TypingLanguage.En, "EN"),
        new(TypingLanguage.Be, "BE")
    ];

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial TypingLanguage Language { get; set; }

    [ObservableProperty]
    public partial string Body { get; set; }

    [ObservableProperty]
    public partial string Code { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady), nameof(HasReadinessIssues))]
    [NotifyCanExecuteChangedFor(nameof(OpenInBrowserCommand), nameof(CopyUrlCommand))]
    public partial IReadOnlyList<string> ReadinessIssues { get; set; } = [];

    public bool IsReady => ReadinessIssues.Count == 0;

    public bool HasReadinessIssues => ReadinessIssues.Count > 0;

    [ObservableProperty]
    public partial bool HasUnsupportedChars { get; set; }

    [ObservableProperty]
    public partial bool IsIntegrityError { get; set; }

    [ObservableProperty]
    public partial bool CanNormalizeForKeyboard { get; set; }

    [ObservableProperty]
    public partial bool CanUndoNormalize { get; set; }

    [ObservableProperty]
    public partial bool CanFindNextOffLayout { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestedLanguage), nameof(SwitchLanguageLabel))]
    public partial TypingLanguage? SuggestedLanguage { get; set; }

    public bool HasSuggestedLanguage => IsCustom && SuggestedLanguage is not null;

    public string SwitchLanguageLabel => SuggestedLanguage is { } lang
        ? $"Переключить на {TypingUiCopy.LanguageBadge(lang)}"
        : string.Empty;

    [ObservableProperty]
    public partial string UnsupportedCharsSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBodyOverLimit { get; set; }

    public string LanguageBadge => TypingUiCopy.LanguageBadge(Language);

    public TypingLanguageOption? SelectedLanguageOption
    {
        get => LanguageOptions.FirstOrDefault(option => option.Language == Language);
        set
        {
            if (value is null || value.Language == Language)
            {
                return;
            }

            Language = value.Language;
            OnPropertyChanged();
        }
    }

    partial void OnTitleChanged(string value) => RefreshAndQueueSave();

    partial void OnLanguageChanged(TypingLanguage value)
    {
        OnPropertyChanged(nameof(SelectedLanguageOption));
        OnPropertyChanged(nameof(LanguageBadge));
        RefreshReadiness();
        QueueSave();
    }

    partial void OnBodyChanged(string value)
    {
        if (!_applyingNormalize)
        {
            _bodyBeforeNormalize = null;
            CanUndoNormalize = false;
        }

        RefreshAndQueueSave();
    }

    private void RefreshAndQueueSave()
    {
        RefreshReadiness();
        QueueSave();
    }

    public async Task SaveQuietAsync()
    {
        if (IsBuiltIn || !_dirty)
        {
            return;
        }

        await _save.SaveNowAsync(PersistNowAsync);
    }

    public void CancelPendingSave() => _save.CancelPending();

    public void Detach()
    {
        _workspace.PropertyChanged -= OnWorkspacePropertyChanged;
        _workspace.AttemptsPanel.PropertyChanged -= OnAttemptsPanelPropertyChanged;
        _save.CancelPending();
    }

    internal void ResumeAutosave()
    {
        if (!_dirty)
        {
            return;
        }

        QueueSave();
    }

    [RelayCommand]
    private void NormalizeForKeyboard()
    {
        if (IsBuiltIn)
        {
            return;
        }

        var normalized = TypingTextNormalizer.NormalizeForKeyboard(Body, Language);
        if (string.Equals(normalized, Body, StringComparison.Ordinal))
        {
            return;
        }

        _bodyBeforeNormalize = Body;
        SetBodyPreservingUndo(normalized);
        CanUndoNormalize = true;
    }

    [RelayCommand]
    private void UndoNormalize()
    {
        if (IsBuiltIn || _bodyBeforeNormalize is not { } previous)
        {
            return;
        }

        _bodyBeforeNormalize = null;
        CanUndoNormalize = false;
        SetBodyPreservingUndo(previous);
    }

    private void SetBodyPreservingUndo(string value)
    {
        _applyingNormalize = true;
        try
        {
            Body = value;
        }
        finally
        {
            _applyingNormalize = false;
        }
    }

    [RelayCommand]
    private void SwitchToSuggestedLanguage()
    {
        if (IsCustom && SuggestedLanguage is { } target)
        {
            Language = target;
        }
    }

    [RelayCommand]
    private void FindNextOffLayout()
    {
        var start = GetBodyCaretIndex?.Invoke() ?? 0;
        var index = TypingTextNormalizer.FindNextOffLayoutIndex(Body, Language, start, preferManual: true);
        if (index >= 0)
        {
            var length = Body is not null && char.IsSurrogatePair(Body, index) ? 2 : 1;
            SelectBodyRange?.Invoke(index, length);
        }
    }

    [RelayCommand]
    private Task DuplicateToMyTextsAsync() => _workspace.DuplicateBuiltInCommand.ExecuteAsync(null);

    [RelayCommand]
    private Task CopyCodeAsync() =>
        TakeCodeShareActions.CopyTextAsync(Code, CopyTextAsync, _workspace.NotifySuccess, "Код скопирован");

    [RelayCommand(CanExecute = nameof(IsReady))]
    private Task CopyUrlAsync() =>
        TakeCodeShareActions.CopyTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса для текста",
            _workspace.NotifyWarning,
            _workspace.NotifySuccess,
            CopyTextAsync);

    [RelayCommand(CanExecute = nameof(IsReady))]
    private Task OpenInBrowserAsync() =>
        TakeCodeShareActions.OpenTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса для текста",
            _workspace.NotifyWarning,
            _workspace.NotifyError,
            OpenUriAsync);

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
        if (IsBuiltIn)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Сменить код",
            "Адрес текста изменится. Старая ссылка перестанет работать. Продолжить?");
        if (!confirmed)
        {
            return;
        }

        try
        {
            await SaveQuietAsync();
            Code = await _shell.Services.For<ITypingTextService>().UseAsync(service => service.RegenerateCode(Id));
            _workspace.MarkTextCodeChanged(Id);
            _workspace.NotifySuccess("Код обновлён");
        }
        catch (QuizSaveException)
        {
            // Already reported by the editor save indicator/toast.
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ExceptionText.Format(ex));
        }
    }

    [RelayCommand]
    private async Task ExportTxtAsync()
    {
        try
        {
            await TypingTxtExport.SaveAsync(
                Title, Body, PickSaveTxtPathAsync ?? _workspace.PickSaveTxtPathAsync, _workspace.NotifySuccess);
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ExceptionText.Format(ex));
        }
    }

    private void QueueSave(bool syncTreeRow = true)
    {
        if (_suppress || IsBuiltIn)
        {
            return;
        }

        _dirty = true;
        _editVersion++;
        if (_integrityIssue is not null)
        {
            _save.CancelPending();
            _shell.MarkSaveFailed(_integrityIssue);
            return;
        }

        if (syncTreeRow)
        {
            _workspace.SyncEditorRow(this);
        }

        _ = _save.SaveDebouncedAsync(PersistNowAsync);
    }

    private async Task PersistNowAsync(CancellationToken cancellationToken)
    {
        if (IsBuiltIn || !_dirty)
        {
            return;
        }

        if (_integrityIssue is not null)
        {
            throw new InvalidTypingTextException(_integrityIssue);
        }

        var editVersion = _editVersion;
        var title = Title;
        var language = Language;
        var body = Body;
        var mode = Mode;
        var allowHints = AllowHints;
        await _shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.Update(Id, title, language, body, mode, allowHints, cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        var modeChanged = mode != _persistedMode;
        _persistedMode = mode;
        if (editVersion == _editVersion)
        {
            _dirty = false;
        }

        _workspace.MarkTextSaved(Id);
        if (modeChanged)
        {
            _workspace.AttemptsPanel.RefreshNow();
        }
    }

    private void RefreshReadiness()
    {
        var stats = TypingTextNormalizer.ComputeStats(Body);
        var minutes = stats.CharCount <= 0
            ? 0
            : Math.Max(1, (int)Math.Ceiling(stats.EstimatedSeconds / 60.0));
        var isBodyOverLimit = (Body?.Length ?? 0) > TypingLimits.MaxBodyLength;
        IsBodyOverLimit = isBodyOverLimit;
        var wordLabel = RussianCopy.Plural(stats.WordCount, "слово", "слова", "слов");
        StatsText = isBodyOverLimit
            ? $"{stats.CharCount} / {TypingLimits.MaxBodyLength} зн. · {stats.WordCount} {wordLabel} · ~{minutes} мин при {TypingTextNormalizer.EstimatedCharsPerMinute} зн/мин"
            : $"{stats.CharCount} зн. · {stats.WordCount} {wordLabel} · ~{minutes} мин при {TypingTextNormalizer.EstimatedCharsPerMinute} зн/мин";

        if ((Title?.Trim().Length ?? 0) > TypingLimits.MaxTitleLength)
        {
            const string titleIssue = "Название текста не должно превышать 120 символов.";
            ShowIntegrityIssue(titleIssue, titleIssue, allowNormalize: false);
            return;
        }

        if (isBodyOverLimit)
        {
            const string bodyIssue = "Текст не должен превышать 4000 символов.";
            var allowNormalize = IsCustom && TypingTextNormalizer.CanImproveByNormalize(Body, Language);
            var bannerMessage = allowNormalize
                ? $"{bodyIssue} Можно убрать лишние пробелы и переносы, нажав «Подготовить для клавиатуры»."
                : bodyIssue;
            ShowIntegrityIssue(bodyIssue, bannerMessage, allowNormalize);
            return;
        }

        _integrityIssue = null;
        IsIntegrityError = false;
        var readiness = TypingReadiness.Check(Body, Language, out var diagnosis);
        ReadinessIssues = readiness.Issues;
        HasUnsupportedChars = diagnosis.Summary is not null;
        var suggested = IsCustom ? diagnosis.SuggestedLanguage : null;
        SuggestedLanguage = suggested;
        CanNormalizeForKeyboard = IsCustom && diagnosis.CanNormalize && suggested is null;
        CanFindNextOffLayout = IsCustom && diagnosis.HasManualOffLayoutChars && suggested is null;
        UnsupportedCharsSummary = diagnosis.Summary ?? string.Empty;
    }

    private void ShowIntegrityIssue(string issueMessage, string bannerMessage, bool allowNormalize)
    {
        _integrityIssue = issueMessage;
        IsIntegrityError = true;
        ReadinessIssues = [issueMessage];
        HasUnsupportedChars = true;
        CanNormalizeForKeyboard = allowNormalize;
        CanFindNextOffLayout = false;
        SuggestedLanguage = null;
        UnsupportedCharsSummary = bannerMessage;
    }
}

public sealed record TypingLanguageOption(TypingLanguage Language, string Label);
