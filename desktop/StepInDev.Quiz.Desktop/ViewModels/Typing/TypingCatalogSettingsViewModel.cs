using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingCatalogSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private readonly TypingWorkspaceViewModel _workspace;
    private readonly DebouncedSaveController _save;
    private bool _suppress;
    private bool _dirty;
    private int _editVersion;
    private LanguageCounts _builtInCounts;
    private LanguageCounts _customReadyCounts;
    private int _customTotalCount;
    private int _customReadyTotalCount;
    private int _customControlCount;

    public TypingCatalogSettingsViewModel(MainViewModel shell, TypingWorkspaceViewModel workspace)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(workspace);
        _shell = shell;
        _workspace = workspace;
        _save = new DebouncedSaveController(shell, workspace.NotifyError, TimeSpan.FromMilliseconds(300));
    }

    internal Func<string, Task<bool>>? CopyTextAsync { get; set; }

    internal Func<string, Task>? OpenUriAsync { get; set; }

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    [ObservableProperty]
    public partial string Code { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool EnableRu { get; set; } = true;

    [ObservableProperty]
    public partial bool EnableEn { get; set; } = true;

    [ObservableProperty]
    public partial bool EnableBe { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowBuiltIn { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowCustom { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady), nameof(HasReadinessIssues), nameof(EmptyWarningText))]
    [NotifyCanExecuteChangedFor(nameof(OpenInBrowserCommand), nameof(CopyUrlCommand))]
    public partial IReadOnlyList<string> ReadinessIssues { get; set; } = [];

    public bool IsReady => ReadinessIssues.Count == 0;

    public bool HasReadinessIssues => ReadinessIssues.Count > 0;

    public string EmptyWarningText => ReadinessIssues.Count > 0 ? ReadinessIssues[0] : string.Empty;

    [ObservableProperty]
    public partial string BuiltInOptionLabel { get; set; } = "Встроенные тексты";

    [ObservableProperty]
    public partial string CustomOptionLabel { get; set; } = "Мои тексты";

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    public async Task LoadAsync()
    {
        var settings = await _shell.Services.For<ITypingCatalogService>().UseAsync(service => service.GetSettings());
        await LoadCountsAsync();
        Apply(settings);
    }

    public async Task RefreshCountsAsync()
    {
        await LoadCountsAsync();
        RefreshSummary();
    }

    private async Task LoadCountsAsync()
    {
        var builtIn = await _shell.Services.For<IBuiltInTypingTexts>().UseAsync(source => Task.FromResult(source.All));
        var custom = await _shell.Services.For<ITypingTextService>().UseAsync(service => service.ListLibrary());
        _builtInCounts = LanguageCounts.From(builtIn.Select(text => text.Language));
        var practiceCustom = custom.Where(entry => entry.Mode == TypingMode.Practice).ToList();
        _customTotalCount = practiceCustom.Count;
        _customControlCount = custom.Count - _customTotalCount;
        var readyCustom = practiceCustom.Where(entry => entry.IsReady).ToList();
        _customReadyTotalCount = readyCustom.Count;
        _customReadyCounts = LanguageCounts.From(readyCustom.Select(entry => entry.Language));
    }

    public async Task SaveQuietAsync()
    {
        if (!_dirty)
        {
            return;
        }

        await _save.SaveNowAsync(PersistNowAsync);
    }

    public void Detach() => _save.CancelPending();

    partial void OnEnableRuChanged(bool value) => OnFilterChanged();

    partial void OnEnableEnChanged(bool value) => OnFilterChanged();

    partial void OnEnableBeChanged(bool value) => OnFilterChanged();

    partial void OnShowBuiltInChanged(bool value) => OnFilterChanged();

    partial void OnShowCustomChanged(bool value) => OnFilterChanged();

    [RelayCommand]
    private Task CopyCodeAsync() =>
        TakeCodeShareActions.CopyTextAsync(Code, CopyTextAsync, _workspace.NotifySuccess, "Код скопирован");

    [RelayCommand(CanExecute = nameof(IsReady))]
    private Task CopyUrlAsync() =>
        TakeCodeShareActions.CopyTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса каталога",
            _workspace.NotifyWarning,
            _workspace.NotifySuccess,
            CopyTextAsync);

    [RelayCommand(CanExecute = nameof(IsReady))]
    private Task OpenInBrowserAsync() =>
        TakeCodeShareActions.OpenTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса каталога",
            _workspace.NotifyWarning,
            _workspace.NotifyError,
            OpenUriAsync);

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
        var confirmed = await ConfirmAsync(
            "Сменить код",
            "Адрес каталога для учеников изменится. Старая ссылка перестанет работать. Продолжить?");
        if (!confirmed)
        {
            return;
        }

        try
        {
            await SaveQuietAsync();
            Code = await _shell.Services.For<ITypingCatalogService>().UseAsync(service => service.RegenerateCode());
            _workspace.NotifySuccess("Код обновлён");
        }
        catch (QuizSaveException)
        {
            // Already reported by the save indicator/toast.
        }
        catch (Exception ex)
        {
            _workspace.NotifyError(ExceptionText.Format(ex));
        }
    }

    private void OnFilterChanged()
    {
        if (_suppress)
        {
            return;
        }

        RefreshSummary();
        QueueSave();
    }

    private void RefreshSummary()
    {
        BuiltInOptionLabel = $"Встроенные тексты ({_builtInCounts.Total})";
        CustomOptionLabel = FormatCustomOptionLabel();

        var visibleRu = EnableRu ? VisibleCount(TypingLanguage.Ru) : 0;
        var visibleEn = EnableEn ? VisibleCount(TypingLanguage.En) : 0;
        var visibleBe = EnableBe ? VisibleCount(TypingLanguage.Be) : 0;
        var total = visibleRu + visibleEn + visibleBe;

        ReadinessIssues = BuildReadinessIssues(total);
        SummaryText = FormatSummaryText(total, visibleRu, visibleEn, visibleBe);
    }

    private int VisibleCount(TypingLanguage language) =>
        (ShowBuiltIn ? _builtInCounts.Get(language) : 0)
        + (ShowCustom ? _customReadyCounts.Get(language) : 0);

    private string FormatCustomOptionLabel()
    {
        if (_customTotalCount == 0)
        {
            return _customControlCount > 0 ? "Мои тексты (0)" : "Мои тексты (пока нет)";
        }

        if (_customReadyTotalCount == _customTotalCount)
        {
            return $"Мои тексты ({_customReadyTotalCount})";
        }

        return $"Мои тексты (готово {_customReadyTotalCount} из {_customTotalCount})";
    }

    private IReadOnlyList<string> BuildReadinessIssues(int total)
    {
        if (!EnableRu && !EnableEn && !EnableBe)
        {
            return ["Не выбран ни один язык — ученики увидят пустой каталог."];
        }

        if (!ShowBuiltIn && !ShowCustom)
        {
            return ["Не выбран ни один источник текстов — ученики увидят пустой каталог."];
        }

        return total == 0
            ? ["Нет готовых текстов для выбранных языков и источников — ученики увидят пустой каталог."]
            : [];
    }

    private string FormatSummaryText(int total, int visibleRu, int visibleEn, int visibleBe)
    {
        if (total == 0)
        {
            return "Сейчас в каталоге нет доступных текстов.";
        }

        var parts = new List<string>(3);
        if (EnableRu)
        {
            parts.Add($"RU: {visibleRu}");
        }

        if (EnableEn)
        {
            parts.Add($"EN: {visibleEn}");
        }

        if (EnableBe)
        {
            parts.Add($"BE: {visibleBe}");
        }

        var word = RussianCopy.Plural(total, "текст", "текста", "текстов");
        return $"Сейчас в каталоге: {total} {word} ({string.Join(", ", parts)})";
    }

    private void QueueSave()
    {
        if (_suppress)
        {
            return;
        }

        _dirty = true;
        _editVersion++;
        _ = _save.SaveDebouncedAsync(PersistNowAsync);
    }

    private async Task PersistNowAsync(CancellationToken cancellationToken)
    {
        if (!_dirty)
        {
            return;
        }

        var editVersion = _editVersion;
        var request = new UpdateTypingCatalogSettingsRequest(
            EnableRu,
            EnableEn,
            EnableBe,
            ShowBuiltIn,
            ShowCustom);
        await _shell.Services.For<ITypingCatalogService>().UseAsync(service =>
            service.UpdateSettings(request, cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        if (editVersion != _editVersion)
        {
            return;
        }

        _dirty = false;
        _shell.MarkSaved();
    }

    private void Apply(TypingCatalogSettings settings)
    {
        _save.CancelPending();
        _suppress = true;
        Code = settings.Code;
        EnableRu = settings.EnableRu;
        EnableEn = settings.EnableEn;
        EnableBe = settings.EnableBe;
        ShowBuiltIn = settings.ShowBuiltIn;
        ShowCustom = settings.ShowCustom;
        _suppress = false;
        _dirty = false;
        RefreshSummary();
    }

    private readonly record struct LanguageCounts(int Ru, int En, int Be)
    {
        public int Total => Ru + En + Be;

        public int Get(TypingLanguage language) => language switch
        {
            TypingLanguage.Ru => Ru,
            TypingLanguage.En => En,
            TypingLanguage.Be => Be,
            _ => 0
        };

        public static LanguageCounts From(IEnumerable<TypingLanguage> languages)
        {
            var ru = 0;
            var en = 0;
            var be = 0;
            foreach (var language in languages)
            {
                switch (language)
                {
                    case TypingLanguage.Ru:
                        ru++;
                        break;
                    case TypingLanguage.En:
                        en++;
                        break;
                    case TypingLanguage.Be:
                        be++;
                        break;
                }
            }

            return new LanguageCounts(ru, en, be);
        }
    }
}
