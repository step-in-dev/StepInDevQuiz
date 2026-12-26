using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingTextEditorViewModel
{
    public TypingAttemptsPanelViewModel AttemptsPanel => _workspace.AttemptsPanel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsResultsTabSelected))]
    public partial bool IsTextTabSelected { get; set; } = true;

    public bool IsResultsTabSelected => IsCustom && !IsTextTabSelected;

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

    partial void OnAllowHintsChanged(bool value) => QueueSave();

    [RelayCommand]
    private void SelectTextTab() => IsTextTabSelected = true;

    [RelayCommand]
    private void SelectResultsTab()
    {
        if (IsCustom)
        {
            IsTextTabSelected = false;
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
