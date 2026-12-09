using Avalonia;
using Avalonia.Controls;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Windowing;
using StepInDev.Quiz.Hosting;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Desktop.Views;

public partial class MainWindow : Window
{
    private PixelPoint _normalPosition;
    private Size _normalClientSize;
    private bool _hasNormalBounds;
    private UiPreferences? _restoredPreferences;
    private bool _allowClose;
    private bool _closingFlushStarted;

    public MainWindow()
    {
        InitializeComponent();
        PositionChanged += OnPositionChanged;
        RestorePlacement();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        SeedNormalBounds();
    }

    protected override void OnResized(WindowResizedEventArgs e)
    {
        base.OnResized(e);

        // Track any normal-state size. Do not filter by Reason: on X11, interactive
        // resizes arrive as Unspecified, so User|Layout-only tracking never saved size.
        if (WindowState == WindowState.Normal)
        {
            RememberNormalBounds(Position, e.ClientSize);
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_allowClose && DataContext is MainViewModel shell)
        {
            e.Cancel = true;
            if (!_closingFlushStarted)
            {
                _closingFlushStarted = true;
                _ = FlushAndCloseAsync(shell);
            }

            return;
        }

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

    private async Task FlushAndCloseAsync(MainViewModel shell)
    {
        try
        {
            await shell.FlushOpenWorkspacesAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }

        _allowClose = true;
        Close();
    }

    private void RestorePlacement()
    {
        _restoredPreferences = LoadPreferences();
        MainWindowPlacement.Apply(this, _restoredPreferences, Screens.All);
    }

    private void SeedNormalBounds()
    {
        if (WindowState == WindowState.Normal)
        {
            RememberNormalBounds(Position, ClientSize);
            return;
        }

        if (_hasNormalBounds || _restoredPreferences is not { } preferences)
        {
            return;
        }

        if (preferences.WindowWidth is { } width
            && preferences.WindowHeight is { } height
            && preferences.WindowX is { } x
            && preferences.WindowY is { } y)
        {
            RememberNormalBounds(
                new PixelPoint((int)Math.Round(x), (int)Math.Round(y)),
                new Size(width, height));
        }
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
        // Normal: read live geometry. Tracking is only needed when closing maximized/
        // minimized, where Position/ClientSize are not the restore bounds.
        if (WindowState == WindowState.Normal || !_hasNormalBounds)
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
        return store.LoadUiPreferences();
    }

    private static FileAppSettingsStore CreateSettingsStore() =>
        new(QuizPaths.GetSettingsPath());
}
