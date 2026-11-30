using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.Hosting;
using StepInDev.Quiz.Desktop.Notifications;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop;

public partial class App : Avalonia.Application
{
    public ServiceProvider? RootServices { get; private set; }

    public DesktopWebServer? WebServer { get; set; }

    public DesktopReviewServer? ReviewServer { get; set; }

    public override void Initialize()
    {
        NumericUpDownAssist.Initialize();
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainViewModel = new MainViewModel(WebServer, ReviewServer);
            var mainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };
            mainViewModel.Notifier = new WindowUserNotifier(mainWindow);
            desktop.MainWindow = mainWindow;
            _ = mainViewModel.BootstrapAsync(services => RootServices = services);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
