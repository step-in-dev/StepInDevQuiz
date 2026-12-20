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
    private bool _suppress;

    public TypingCatalogSettingsViewModel(MainViewModel shell, TypingWorkspaceViewModel workspace)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(workspace);
        _shell = shell;
        _workspace = workspace;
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
        Apply(settings);
        await RefreshCountAsync();
    }

    public async Task SaveQuietAsync()
    {
        try
        {
            await PersistAsync();
        }
        catch (Exception ex)
        {
            throw new QuizSaveException(ex);
        }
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
            "Нет адреса для свободного тренажёра",
            _workspace.NotifyWarning,
            _workspace.NotifySuccess,
            CopyTextAsync);

    [RelayCommand]
    private Task OpenInBrowserAsync() =>
        TakeCodeShareActions.OpenTakeUrlAsync(
            _shell.SelectedUrl,
            Code,
            "Нет адреса для свободного тренажёра",
            _workspace.NotifyWarning,
            _workspace.NotifyError,
            OpenUriAsync);

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
        var confirmed = await ConfirmAsync(
            "Сменить код",
            "Адрес свободного тренажёра изменится. Старая ссылка перестанет работать. Продолжить?");
        if (!confirmed)
        {
            return;
        }

        try
        {
            Code = await _shell.Services.For<ITypingCatalogService>().UseAsync(service => service.RegenerateCode());
            _workspace.CatalogCode = Code;
            _workspace.NotifySuccess("Код обновлён");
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

        _ = PersistFromAutosaveAsync();
    }

    private async Task PersistFromAutosaveAsync()
    {
        try
        {
            await PersistAsync();
        }
        catch (Exception)
        {
            // PersistAsync already reported the failure.
        }
    }

    private async Task PersistAsync()
    {
        if (_suppress)
        {
            return;
        }

        try
        {
            _shell.BeginSaving();
            await _shell.Services.For<ITypingCatalogService>().UseAsync(service =>
                service.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
                    EnableRu,
                    EnableEn,
                    EnableBe,
                    ShowBuiltIn,
                    ShowCustom)));
            _shell.MarkSaved();
            await RefreshCountAsync();
        }
        catch (Exception ex)
        {
            _shell.MarkSaveFailed(ex);
            _workspace.NotifyCaughtError(ex);
            throw;
        }
    }

    private async Task RefreshCountAsync()
    {
        var builtIn = await _shell.Services.For<IBuiltInTypingTexts>().UseAsync(texts =>
            Task.FromResult(texts.All));
        var custom = await _shell.Services.For<ITypingTextService>().UseAsync(service => service.ListLibrary());
        var count = 0;
        if (ShowBuiltIn)
        {
            count += builtIn.Count(text => IsLanguageEnabled(text.Language));
        }

        if (ShowCustom)
        {
            count += custom.Count(text => text.IsReady && IsLanguageEnabled(text.Language));
        }

        AvailableCount = count;
        HasAvailableTexts = count > 0;
        SummaryText = count > 0
            ? $"Доступно текстов: {count}"
            : "Нет доступных текстов — включите хотя бы один язык и источник.";
    }

    private void Apply(TypingCatalogSettings settings)
    {
        _suppress = true;
        Code = settings.Code;
        EnableRu = settings.EnableRu;
        EnableEn = settings.EnableEn;
        EnableBe = settings.EnableBe;
        ShowBuiltIn = settings.ShowBuiltIn;
        ShowCustom = settings.ShowCustom;
        _suppress = false;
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
