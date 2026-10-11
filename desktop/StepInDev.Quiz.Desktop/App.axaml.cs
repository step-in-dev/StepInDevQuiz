using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Desktop.Hosting;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop;

public partial class App : Avalonia.Application
{
    public ServiceProvider? RootServices { get; private set; }

    public DesktopWebServer? WebServer { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainViewModel = new MainViewModel(WebServer);
            desktop.MainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };
            _ = mainViewModel.BootstrapAsync(services => RootServices = services);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
