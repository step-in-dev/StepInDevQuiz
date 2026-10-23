using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleBandEditorViewModel : ViewModelBase
{
    public MarkScaleBandEditorViewModel(int minPercent = 0, int maxPercent = 100, string label = "")
    {
        MinPercent = minPercent;
        MaxPercent = maxPercent;
        Label = label;
    }

    [ObservableProperty]
    public partial decimal? MinPercent { get; set; }

    [ObservableProperty]
    public partial decimal? MaxPercent { get; set; }

    [ObservableProperty]
    public partial string Label { get; set; }
}
