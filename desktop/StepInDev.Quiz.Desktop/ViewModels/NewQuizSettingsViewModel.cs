using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class NewQuizSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public NewQuizSettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public Action? CloseRequested { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsControlMode))]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitMinutesEnabled))]
    public partial bool IsPracticeMode { get; set; }

    public bool IsControlMode
    {
        get => !IsPracticeMode;
        set
        {
            if (value)
            {
                IsPracticeMode = false;
            }
        }
    }

    [ObservableProperty]
    public partial decimal? TimeLimitMinutes { get; set; } = QuizLimits.DefaultTimeLimitMinutes;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public bool IsTimeLimitMinutesEnabled => IsControlMode;

    public async Task LoadAsync()
    {
        try
        {
            var defaults = await _shell.UseNewQuizDefaultsStoreAsync(store => store.Load());
            ApplyDefaults(defaults.Normalized());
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
            var mode = IsPracticeMode ? QuizMode.Practice : QuizMode.Control;
            var defaults = new NewQuizDefaults(mode, NormalizeTimeLimitMinutes(TimeLimitMinutes))
                .Normalized();
            await _shell.UseNewQuizDefaultsStoreAsync(store => store.Save(defaults));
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

    private void ApplyDefaults(NewQuizDefaults defaults)
    {
        IsPracticeMode = defaults.Mode == QuizMode.Practice;
        TimeLimitMinutes = defaults.TimeLimitMinutes;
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
