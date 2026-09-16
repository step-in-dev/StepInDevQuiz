using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string HostStatus { get; set; } = "Stopped";

    [ObservableProperty]
    public partial string ListenUrl { get; set; } = string.Empty;
}
