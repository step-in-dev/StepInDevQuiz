using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class LlmSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public LlmSettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public Action? CloseRequested { get; set; }

    [ObservableProperty]
    public partial string BaseUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ApiKey { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Model { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RequestLogPath { get; set; } = string.Empty;

    public async Task LoadAsync()
    {
        try
        {
            var settings = await _shell.UseLlmSettingsStoreAsync(store => store.Load());
            BaseUrl = settings.BaseUrl;
            ApiKey = settings.ApiKey;
            Model = settings.Model;
            Status = string.Empty;
            RequestLogPath = _shell.GetLlmRequestLogPath() ?? string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            var settings = new LlmSettings(BaseUrl, ApiKey, Model).Normalized();
            await _shell.UseLlmSettingsStoreAsync(store => store.Save(settings));
            BaseUrl = settings.BaseUrl;
            ApiKey = settings.ApiKey;
            Model = settings.Model;
            CloseRequested?.Invoke();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void OpenRequestLog()
    {
        try
        {
            _shell.OpenLlmRequestLog();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }
}
