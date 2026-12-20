using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    private string? _integrityIssue;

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
        _suppress = false;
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
        _suppress = false;
        RefreshReadiness();
    }

    internal Func<string, Task<bool>>? CopyTextAsync { get; set; }

    internal Func<string, Task>? OpenUriAsync { get; set; }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    internal Func<string, Task<string?>>? PickSaveTxtPathAsync { get; set; }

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
    [NotifyPropertyChangedFor(nameof(ShowReadyDot), nameof(ShowNotReadyDot))]
    public partial bool IsReady { get; set; }

    [ObservableProperty]
    public partial string ReadinessTooltip { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasUnsupportedChars { get; set; }

    [ObservableProperty]
    public partial bool CanNormalizeForKeyboard { get; set; }

    [ObservableProperty]
    public partial string UnsupportedCharsSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBodyOverLimit { get; set; }

    public string LanguageBadge => TypingUiCopy.LanguageBadge(Language);

    public bool ShowReadyDot => IsCustom && IsReady;

    public bool ShowNotReadyDot => IsCustom && !IsReady;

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

    partial void OnBodyChanged(string value) => RefreshAndQueueSave();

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

    public void Detach() => _save.CancelPending();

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

        Body = TypingTextNormalizer.NormalizeForKeyboard(Body, Language);
    }

    [RelayCommand]
    private Task DuplicateToMyTextsAsync() => _workspace.DuplicateBuiltInCommand.ExecuteAsync(null);

    [RelayCommand]
    private Task CopyCodeAsync() =>
        TakeCodeShareActions.CopyTextAsync(Code, CopyTextAsync, _workspace.NotifySuccess, "Код скопирован");

    [RelayCommand]
    private Task CopyUrlAsync() =>
        TakeCodeShareActions.CopyTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса для текста",
            _workspace.NotifyWarning,
            _workspace.NotifySuccess,
            CopyTextAsync);

    [RelayCommand]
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
            var suggested = SanitizeFileName(TypingText.DisplayTitle(Title)) + ".txt";
            var path = PickSaveTxtPathAsync is not null
                ? await PickSaveTxtPathAsync(suggested)
                : await ShellDialogs.PickSaveTxtPathAsync(suggested);
            if (path is null)
            {
                return;
            }

            await File.WriteAllTextAsync(path, Body ?? string.Empty);
            _workspace.NotifySuccess("Текст сохранён");
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ExceptionText.Format(ex));
        }
    }

    private void QueueSave()
    {
        if (_suppress || IsBuiltIn)
        {
            return;
        }

        _dirty = true;
        _editVersion++;
        _workspace.SyncEditorRow(this);
        if (_integrityIssue is not null)
        {
            _save.CancelPending();
            _shell.MarkSaveFailed(_integrityIssue);
            return;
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
        await _shell.Services.For<ITypingTextService>().UseAsync(service =>
            service.Update(Id, title, language, body, cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        if (editVersion != _editVersion)
        {
            return;
        }

        _dirty = false;
        _workspace.MarkTextSaved(Id);
    }

    private void RefreshReadiness()
    {
        var stats = TypingTextNormalizer.ComputeStats(Body);
        var minutes = stats.CharCount <= 0
            ? 0
            : Math.Max(1, (int)Math.Ceiling(stats.EstimatedSeconds / 60.0));
        var isBodyOverLimit = (Body?.Length ?? 0) > TypingLimits.MaxBodyLength;
        IsBodyOverLimit = isBodyOverLimit;
        StatsText = isBodyOverLimit
            ? $"{stats.CharCount} / {TypingLimits.MaxBodyLength} зн. · {stats.WordCount} слов · ~{minutes} мин при 250 зн/мин"
            : $"{stats.CharCount} зн. · {stats.WordCount} слов · ~{minutes} мин при 250 зн/мин";

        if ((Title?.Trim().Length ?? 0) > TypingLimits.MaxTitleLength)
        {
            ShowIntegrityIssue("Название текста не должно превышать 120 символов.");
            return;
        }

        if (isBodyOverLimit)
        {
            ShowIntegrityIssue("Текст не должен превышать 4000 символов.");
            return;
        }

        _integrityIssue = null;
        var draft = TypingText.Create(
            Title ?? string.Empty,
            Language,
            Body ?? string.Empty,
            folderId: null,
            TimeProvider.System,
            string.IsNullOrWhiteSpace(Code) ? "AAAAAA" : Code);
        var readiness = TypingReadiness.Check(draft);
        IsReady = readiness.IsReady;
        ReadinessTooltip = readiness.IsReady
            ? "Готов к прохождению"
            : string.Join(" ", readiness.Issues);
        var layoutIssue = TypingReadiness.LayoutIssue(Body, Language);
        HasUnsupportedChars = layoutIssue is not null;
        CanNormalizeForKeyboard = IsCustom && TypingTextNormalizer.CanImproveByNormalize(Body, Language);
        UnsupportedCharsSummary = layoutIssue ?? string.Empty;
    }

    private void ShowIntegrityIssue(string message)
    {
        _integrityIssue = message;
        IsReady = false;
        ReadinessTooltip = message;
        HasUnsupportedChars = true;
        CanNormalizeForKeyboard = false;
        UnsupportedCharsSummary = message;
    }

    private static string SanitizeFileName(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(title.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return cleaned.Length == 0 ? "text" : cleaned;
    }
}

public sealed record TypingLanguageOption(TypingLanguage Language, string Label);
