using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Windowing;
using StepInDev.Quiz.Hosting;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Desktop.Views;

public partial class MainWindow : Window
{
    internal const double CaptionButtonsReserveWidth = 144;

    private const double TitleBarDragThreshold = 4;
    private const int UrlColumnIndex = 3;
    private const double UrlColumnMinWidth = 170;
    private const double UrlColumnMaxWidth = 340;

    private static readonly AvaloniaProperty[] ChromeLayoutProperties =
    [
        IsExtendedIntoWindowDecorationsProperty,
        OffScreenMarginProperty,
        WindowDecorationMarginProperty,
        WindowStateProperty,
        IsActiveProperty,
    ];

    private readonly string? _settingsPath;
    private readonly bool _isComponentInitialized;
    private PixelPoint _normalPosition;
    private Size _normalClientSize;
    private bool _hasNormalBounds;
    private UiPreferences? _restoredPreferences;
    private bool _allowClose;
    private bool _closingFlushStarted;
    private bool _closed;
    private Point? _headerDragStart;
    private PointerPressedEventArgs? _pendingHeaderDrag;
    private MainViewModel? _subscribedShell;

    public MainWindow()
        : this(settingsPath: null)
    {
    }

    internal MainWindow(string? settingsPath)
    {
        _settingsPath = settingsPath;
        InitializeComponent();
        _isComponentInitialized = true;
        ConfigureTitleBarInteraction();
        UpdateChromeLayout();
        UpdateUrlColumnLayout();
        PositionChanged += OnPositionChanged;
        RestorePlacement();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        UpdateChromeLayout();
        SeedNormalBounds();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_subscribedShell is not null)
        {
            _subscribedShell.PropertyChanged -= OnShellPropertyChanged;
        }

        _subscribedShell = DataContext as MainViewModel;
        if (_subscribedShell is not null)
        {
            _subscribedShell.PropertyChanged += OnShellPropertyChanged;
        }

        UpdateUrlColumnLayout();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (ChromeLayoutProperties.Contains(change.Property))
        {
            UpdateChromeLayout();
        }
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
            if (_closingFlushStarted)
            {
                e.Cancel = true;
                base.OnClosing(e);
                return;
            }

            var flushTask = shell.FlushOpenWorkspacesAsync();
            if (!flushTask.IsCompleted)
            {
                e.Cancel = true;
                _closingFlushStarted = true;
                _ = FinishCloseAfterFlushAsync(flushTask);
                base.OnClosing(e);
                return;
            }

            if (flushTask.IsFaulted)
            {
                System.Diagnostics.Debug.WriteLine(flushTask.Exception);
            }

            _allowClose = true;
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

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        if (_subscribedShell is not null)
        {
            _subscribedShell.PropertyChanged -= OnShellPropertyChanged;
            _subscribedShell = null;
        }

        base.OnClosed(e);
    }

    private async Task FinishCloseAfterFlushAsync(Task flushTask)
    {
        try
        {
            await flushTask.ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }

        Dispatcher.UIThread.Post(() =>
        {
            _allowClose = true;
            if (!_closed)
            {
                Close();
            }
        });
    }

    internal void ApplyChromeLayout(bool isExtended, Thickness offScreenMargin) =>
        ApplyChromeLayout(isExtended, offScreenMargin, WindowState, OperatingSystem.IsLinux(), IsActive);

    internal void ApplyChromeLayout(
        bool isExtended,
        Thickness offScreenMargin,
        WindowState windowState,
        bool isLinux,
        bool isActive = true)
    {
        if (!_isComponentInitialized)
        {
            return;
        }

        RootHost.Margin = isExtended ? offScreenMargin : default;
        AppBrandBadge.IsVisible = isExtended;
        CaptionButtonsSpacer.Width = isExtended ? CaptionButtonsReserveWidth : 0;
        HeaderBar.Padding = isExtended
            ? new Thickness(8, 2, 0, 2)
            : new Thickness(8, 6, 8, 4);

        var showFrameBorder = isLinux && isExtended && windowState == WindowState.Normal;
        WindowFrameBorder.IsVisible = showFrameBorder;
        if (showFrameBorder)
        {
            WindowFrameBorder.BorderBrush = ResolveWindowFrameBorderBrush(isActive);
        }
    }

    private IBrush? ResolveWindowFrameBorderBrush(bool isActive)
    {
        var key = isActive ? "WindowFrameActiveBorderBrush" : "WindowFrameInactiveBorderBrush";
        return this.TryGetResource(key, ActualThemeVariant, out var value)
            ? value as IBrush
            : null;
    }

    private void UpdateChromeLayout() =>
        ApplyChromeLayout(IsExtendedIntoWindowDecorations, OffScreenMargin);

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or nameof(MainViewModel.IsServerRunning))
        {
            UpdateUrlColumnLayout();
        }
    }

    private void UpdateUrlColumnLayout()
    {
        if (!_isComponentInitialized || HeaderGrid.ColumnDefinitions.Count <= UrlColumnIndex)
        {
            return;
        }

        var urlColumn = HeaderGrid.ColumnDefinitions[UrlColumnIndex];
        if ((DataContext as MainViewModel)?.IsServerRunning == true)
        {
            urlColumn.Width = new GridLength(2, GridUnitType.Star);
            urlColumn.MinWidth = UrlColumnMinWidth;
            urlColumn.MaxWidth = UrlColumnMaxWidth;
        }
        else
        {
            urlColumn.Width = new GridLength(0);
            urlColumn.MinWidth = 0;
            urlColumn.MaxWidth = 0;
        }
    }

    private void ConfigureTitleBarInteraction()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        // Avalonia's X11 CSD intercepts ButtonPress on ElementRole=TitleBar immediately for
        // _NET_WM_MOVERESIZE and never delivers double-clicks. Handle drag + double-click here.
        WindowDecorationProperties.SetElementRole(HeaderBar, WindowDecorationsElementRole.User);
        HeaderBar.PointerPressed += OnHeaderBarPointerPressed;
        PointerMoved += OnWindowPointerMoved;
        PointerReleased += OnWindowPointerReleased;
    }

    private void OnHeaderBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsExtendedIntoWindowDecorations
            || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            || IsInteractiveHeaderSource(e.Source as Visual))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            ClearPendingHeaderDrag();
            ToggleMaximizeState();
            e.Handled = true;
            return;
        }

        _headerDragStart = e.GetPosition(this);
        _pendingHeaderDrag = e;
    }

    private void OnWindowPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_headerDragStart is not { } start || _pendingHeaderDrag is not { } press)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ClearPendingHeaderDrag();
            return;
        }

        var current = e.GetPosition(this);
        if (Math.Abs(current.X - start.X) < TitleBarDragThreshold
            && Math.Abs(current.Y - start.Y) < TitleBarDragThreshold)
        {
            return;
        }

        ClearPendingHeaderDrag();
        BeginMoveDrag(press);
    }

    private void OnWindowPointerReleased(object? sender, PointerReleasedEventArgs e) =>
        ClearPendingHeaderDrag();

    private void ClearPendingHeaderDrag()
    {
        _headerDragStart = null;
        _pendingHeaderDrag = null;
    }

    internal void ToggleMaximizeState()
    {
        if (!CanMaximize)
        {
            return;
        }

        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    internal bool IsInteractiveHeaderSource(Visual? source)
    {
        for (var current = source; current is not null && !ReferenceEquals(current, HeaderBar); current = current.GetVisualParent())
        {
            if (current is Button or ComboBox or NumericUpDown or TextBox)
            {
                return true;
            }

            if (current is Control control
                && WindowDecorationProperties.GetElementRole(control) == WindowDecorationsElementRole.User)
            {
                return true;
            }
        }

        return false;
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

    private UiPreferences LoadPreferences()
    {
        var store = CreateSettingsStore();
        return store.LoadUiPreferences();
    }

    private FileAppSettingsStore CreateSettingsStore() =>
        new(_settingsPath ?? QuizPaths.GetSettingsPath());
}
