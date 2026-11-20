using System.Collections.ObjectModel;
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
        ScaleChoices.Add(new MarkScaleChoice(null, "Без шкалы"));
    }

    public Action? CloseRequested { get; set; }

    public ObservableCollection<MarkScaleChoice> ScaleChoices { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsControlMode))]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitMinutesEnabled))]
    [NotifyPropertyChangedFor(nameof(IsMarkScaleEnabled))]
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleEnabled))]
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
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleNone))]
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleByPoints))]
    [NotifyPropertyChangedFor(nameof(IsQuestionShuffleAll))]
    public partial QuestionShuffle QuestionShuffle { get; set; } = QuestionShuffle.All;

    [ObservableProperty]
    public partial MarkScaleChoice? SelectedScale { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public bool IsTimeLimitMinutesEnabled => IsControlMode;

    public bool IsMarkScaleEnabled => IsControlMode;

    public bool IsQuestionShuffleEnabled => IsControlMode;

    public bool IsQuestionShuffleNone
    {
        get => QuestionShuffle == QuestionShuffle.None;
        set
        {
            if (value)
            {
                QuestionShuffle = QuestionShuffle.None;
            }
        }
    }

    public bool IsQuestionShuffleByPoints
    {
        get => QuestionShuffle == QuestionShuffle.ByPoints;
        set
        {
            if (value)
            {
                QuestionShuffle = QuestionShuffle.ByPoints;
            }
        }
    }

    public bool IsQuestionShuffleAll
    {
        get => QuestionShuffle == QuestionShuffle.All;
        set
        {
            if (value)
            {
                QuestionShuffle = QuestionShuffle.All;
            }
        }
    }

    public async Task LoadAsync()
    {
        try
        {
            var defaults = await _shell.Services.For<INewQuizDefaultsStore>().UseAsync(store => store.Load());
            ApplyDefaults(defaults.Normalized());

            ScaleChoices.Clear();
            ScaleChoices.Add(new MarkScaleChoice(null, "Без шкалы"));
            foreach (var scale in _shell.MarkScales)
            {
                ScaleChoices.Add(new MarkScaleChoice(scale.Id, scale.Name));
            }

            var defaultScale = _shell.MarkScales.FirstOrDefault(scale => scale.IsDefaultForNewQuizzes);
            SelectedScale = defaultScale is null
                ? ScaleChoices[0]
                : ScaleChoices.FirstOrDefault(choice => choice.Id == defaultScale.Id) ?? ScaleChoices[0];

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
            var defaults = new NewQuizDefaults(
                    mode,
                    NormalizeTimeLimitMinutes(TimeLimitMinutes),
                    QuestionShuffle)
                .Normalized();
            await _shell.Services.For<INewQuizDefaultsStore>().UseAsync(store => store.Save(defaults));
            await _shell.Services.For<IMarkScaleService>().UseAsync(service =>
                service.SetDefaultForNewQuizzes(SelectedScale?.Id));
            await _shell.ReloadMarkScalesAsync();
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
        QuestionShuffle = defaults.QuestionShuffle;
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
