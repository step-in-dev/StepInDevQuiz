using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop;

public partial class App : Application
{
    public IServiceProvider? Services { get; set; }

    public string ListenUrl { get; set; } = string.Empty;

    public string HostStatus { get; set; } = string.Empty;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel
                {
                    HostStatus = HostStatus,
                    ListenUrl = ListenUrl
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
