using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop;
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
    private IReadOnlyList<BuiltInTypingText> _builtInTexts = [];
    private IReadOnlyList<TypingTextLibraryEntry> _customTexts = [];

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
    public partial int AvailableCount { get; set; }

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasAvailableTexts { get; set; } = true;

    public async Task LoadAsync()
    {
        var settings = await _shell.Services.For<ITypingCatalogService>().UseAsync(service => service.GetSettings());
        _builtInTexts = await _shell.Services.For<IBuiltInTypingTexts>().UseAsync(texts =>
            Task.FromResult(texts.All));
        _customTexts = await _shell.Services.For<ITypingTextService>().UseAsync(service => service.ListLibrary());
        Apply(settings);
        UpdateSummary();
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

    internal void SyncCustomTexts(IReadOnlyList<TypingTextLibraryEntry> customTexts)
    {
        ArgumentNullException.ThrowIfNull(customTexts);
        _customTexts = customTexts;
        UpdateSummary();
    }

    partial void OnEnableRuChanged(bool value) => QueueSave();

    partial void OnEnableEnChanged(bool value) => QueueSave();

    partial void OnEnableBeChanged(bool value) => QueueSave();

    partial void OnShowBuiltInChanged(bool value) => QueueSave();

    partial void OnShowCustomChanged(bool value) => QueueSave();

    [RelayCommand]
    private Task CopyCodeAsync() =>
        TakeCodeShareActions.CopyTextAsync(Code, CopyTextAsync, _workspace.NotifySuccess, "Код скопирован");

    [RelayCommand]
    private Task CopyUrlAsync() =>
        TakeCodeShareActions.CopyTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса каталога",
            _workspace.NotifyWarning,
            _workspace.NotifySuccess,
            CopyTextAsync);

    [RelayCommand]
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
            _workspace.CatalogCode = Code;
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

    private void QueueSave()
    {
        if (_suppress)
        {
            return;
        }

        _dirty = true;
        _editVersion++;
        UpdateSummary();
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

    private void UpdateSummary()
    {
        var count = 0;
        if (ShowBuiltIn)
        {
            count += _builtInTexts.Count(text => IsLanguageEnabled(text.Language));
        }

        if (ShowCustom)
        {
            count += _customTexts.Count(text => text.IsReady && IsLanguageEnabled(text.Language));
        }

        AvailableCount = count;
        HasAvailableTexts = count > 0;
        SummaryText = count > 0
            ? $"Доступно текстов: {count}"
            : "Нет доступных текстов — включите хотя бы один язык и источник.";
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
        _workspace.CatalogCode = settings.Code;
    }

    private bool IsLanguageEnabled(TypingLanguage language) => language switch
    {
        TypingLanguage.Ru => EnableRu,
        TypingLanguage.En => EnableEn,
        TypingLanguage.Be => EnableBe,
        _ => false
    };
}
