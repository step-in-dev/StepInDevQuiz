using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingTextEditorViewModel
{
    public TypingAttemptsPanelViewModel? AttemptsPanel => IsCustom ? _workspace.AttemptsPanel : null;

    public string ResultsTabHeader => _workspace.AttemptsPanel.TabHeader;

    public bool IsTextTabSelected => !IsResultsTabSelected;

    public bool IsResultsTabSelected => IsCustom && _workspace.IsResultsTabSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPracticeMode), nameof(IsControlMode), nameof(ModeText))]
    public partial TypingMode Mode { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HintsText))]
    public partial bool AllowHints { get; set; }

    public bool IsPracticeMode => Mode == TypingMode.Practice;

    public bool IsControlMode => IsCustom && Mode == TypingMode.Control;

    public string ModeText => Mode == TypingMode.Control ? "Контроль" : "Практика";

    public string HintsText => AllowHints ? "С подсказками" : "Без подсказок";

    partial void OnModeChanged(TypingMode value) => QueueSave();

    partial void OnAllowHintsChanged(bool value) => QueueSave(syncTreeRow: false);

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TypingWorkspaceViewModel.IsResultsTabSelected))
        {
            OnPropertyChanged(nameof(IsTextTabSelected));
            OnPropertyChanged(nameof(IsResultsTabSelected));
        }
    }

    private void OnAttemptsPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TypingAttemptsPanelViewModel.TabHeader))
        {
            OnPropertyChanged(nameof(ResultsTabHeader));
        }
    }

    [RelayCommand]
    private void SelectTextTab() => _workspace.IsResultsTabSelected = false;

    [RelayCommand]
    private void SelectResultsTab()
    {
        if (!IsCustom)
        {
            return;
        }

        _workspace.IsResultsTabSelected = true;
        if (_dirty && _integrityIssue is null)
        {
            _ = SaveAndRefreshAttemptsAsync();
            return;
        }

        if (ReferenceEquals(_workspace.Editor, this))
        {
            _workspace.AttemptsPanel.RefreshNow();
        }
    }

    private async Task SaveAndRefreshAttemptsAsync()
    {
        var modeBefore = _persistedMode;
        try
        {
            await SaveQuietAsync();
        }
        catch (QuizSaveException)
        {
            // Already reported by the editor save indicator/toast.
        }

        if (ReferenceEquals(_workspace.Editor, this) && _persistedMode == modeBefore)
        {
            _workspace.AttemptsPanel.RefreshNow();
        }
    }

    [RelayCommand]
    private void SetMode(TypingMode mode)
    {
        if (IsCustom && Enum.IsDefined(mode))
        {
            Mode = mode;
        }
    }

    [RelayCommand]
    private void SetAllowHints(bool allowHints)
    {
        if (IsCustom)
        {
            AllowHints = allowHints;
        }
    }
}
