using Avalonia;
using Avalonia.Controls;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Windowing;
using StepInDev.Quiz.Hosting;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Desktop.Views;

public partial class MainWindow : Window
{
    private PixelPoint _normalPosition;
    private Size _normalClientSize;
    private bool _hasNormalBounds;

    public MainWindow()
    {
        InitializeComponent();
        PositionChanged += OnPositionChanged;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        var preferences = LoadPreferences();
        MainWindowPlacement.Apply(this, preferences, Screens.All);

        if (WindowState == WindowState.Normal)
        {
            RememberNormalBounds(Position, ClientSize);
        }
        else if (!_hasNormalBounds
                 && preferences.WindowWidth is { } width
                 && preferences.WindowHeight is { } height
                 && preferences.WindowX is { } x
                 && preferences.WindowY is { } y)
        {
            RememberNormalBounds(
                new PixelPoint((int)Math.Round(x), (int)Math.Round(y)),
                new Size(width, height));
        }
    }

    protected override void OnResized(WindowResizedEventArgs e)
    {
        base.OnResized(e);

        if (WindowState != WindowState.Normal)
        {
            return;
        }

        if (e.Reason is WindowResizeReason.User or WindowResizeReason.Layout)
        {
            RememberNormalBounds(Position, e.ClientSize);
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        try
        {
            SavePlacement();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }

        base.OnClosing(e);
    }

    private void OnPositionChanged(object? sender, PixelPointEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            RememberNormalBounds(e.Point, _hasNormalBounds ? _normalClientSize : ClientSize);
        }
    }

    private void RememberNormalBounds(PixelPoint position, Size clientSize)
    {
        _normalPosition = position;
        _normalClientSize = clientSize;
        _hasNormalBounds = true;
    }

    private void SavePlacement()
    {
        if (!_hasNormalBounds)
        {
            RememberNormalBounds(Position, ClientSize);
        }

        var store = CreateSettingsStore();
        var state = WindowState == WindowState.Minimized ? WindowState.Normal : WindowState;
        store.Update(current => MainWindowPlacement.Capture(
            current,
            _normalPosition,
            _normalClientSize,
            state));
    }

    private static UiPreferences LoadPreferences()
    {
        var store = CreateSettingsStore();
        return ((IUiPreferencesStore)store).Load().GetAwaiter().GetResult();
    }

    private static FileAppSettingsStore CreateSettingsStore() =>
        new(QuizPaths.GetSettingsPath());
}
