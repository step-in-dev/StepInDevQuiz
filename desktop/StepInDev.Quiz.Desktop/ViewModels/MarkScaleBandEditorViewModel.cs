using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleBandEditorViewModel : ViewModelBase
{
    public MarkScaleBandEditorViewModel(
        int fromPercent = 0,
        int toPercent = 100,
        string label = "",
        bool isFromEditable = true)
    {
        FromPercent = fromPercent;
        ToPercent = toPercent;
        Label = label;
        IsFromEditable = isFromEditable;
        MinFromPercent = MarkScalePreferences.MinPercent;
        MaxFromPercent = MarkScalePreferences.MaxPercent;
    }

    [ObservableProperty]
    public partial decimal? FromPercent { get; set; }

    [ObservableProperty]
    public partial int ToPercent { get; set; }

    /// <summary>NumericUpDown minimum for <see cref="FromPercent"/> (feasible window).</summary>
    [ObservableProperty]
    public partial decimal MinFromPercent { get; set; }

    /// <summary>NumericUpDown maximum for <see cref="FromPercent"/> (feasible window).</summary>
    [ObservableProperty]
    public partial decimal MaxFromPercent { get; set; }

    [ObservableProperty]
    public partial string Label { get; set; }

    [ObservableProperty]
    public partial bool IsFromEditable { get; set; }
}
