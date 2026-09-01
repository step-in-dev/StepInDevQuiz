using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Tests.Launcher.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Greeting { get; set; } = "StepInDev Tests Desktop";
}
