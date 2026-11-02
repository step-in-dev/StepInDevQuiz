using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TakingSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public TakingSettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public Action? CloseRequested { get; set; }

    [ObservableProperty]
    public partial bool CollectStudentInfo { get; set; }

    [ObservableProperty]
    public partial bool ForwardOnly { get; set; } = TakingPreferences.DefaultForwardOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitMinutesEnabled))]
    public partial bool LimitTime { get; set; }

    [ObservableProperty]
    public partial decimal? TimeLimitMinutes { get; set; } = QuizLimits.DefaultTimeLimitMinutes;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public bool IsTimeLimitMinutesEnabled => LimitTime;

    public async Task LoadAsync()
    {
        try
        {
            var preferences = await _shell.UseTakingPreferencesStoreAsync(store => store.Load());
            ApplyPreferences(preferences.Normalized());
            Status = string.Empty;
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
            int? minutes = LimitTime ? NormalizeTimeLimitMinutes(TimeLimitMinutes) : null;
            var preferences = new TakingPreferences(CollectStudentInfo, minutes, ForwardOnly).Normalized();
            await _shell.UseTakingPreferencesStoreAsync(store => store.Save(preferences));
            _shell.ApplyTakingPreferences(preferences);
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

    partial void OnLimitTimeChanged(bool value)
    {
        if (value && TimeLimitMinutes is null)
        {
            TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes;
        }
    }

    partial void OnTimeLimitMinutesChanged(decimal? value)
    {
        if (value is null)
        {
            TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes;
        }
    }

    private void ApplyPreferences(TakingPreferences preferences)
    {
        CollectStudentInfo = preferences.CollectStudentInfo;
        ForwardOnly = preferences.ForwardOnly;
        LimitTime = preferences.TimeLimitMinutes is not null;
        TimeLimitMinutes = preferences.TimeLimitMinutes ?? QuizLimits.DefaultTimeLimitMinutes;
    }

    private static int NormalizeTimeLimitMinutes(decimal? minutes)
    {
        if (minutes is null)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        var value = (int)minutes.Value;
        if (value is < QuizLimits.MinTimeLimitMinutes or > QuizLimits.MaxTimeLimitMinutes)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        return value;
    }
}
