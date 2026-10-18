using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Windowing;

public static class MainWindowPlacement
{
    public const int MinVisibleWidth = 80;

    public const int MinVisibleHeight = 80;

    public readonly record struct PlacementPlan(
        double? Width,
        double? Height,
        PixelPoint? Position,
        bool Maximized);

    public static bool IsPlacementVisible(PixelRect windowRect, IEnumerable<PixelRect> workingAreas)
    {
        ArgumentNullException.ThrowIfNull(workingAreas);

        if (windowRect.Width <= 0 || windowRect.Height <= 0)
        {
            return false;
        }

        foreach (var area in workingAreas)
        {
            var overlap = windowRect.Intersect(area);
            if (overlap.Width >= MinVisibleWidth && overlap.Height >= MinVisibleHeight)
            {
                return true;
            }
        }

        return false;
    }

    public static PlacementPlan Resolve(
        UiPreferences preferences,
        Size fallbackSize,
        IEnumerable<PixelRect> workingAreas)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(workingAreas);

        var normalized = preferences.Normalized();
        var width = normalized.WindowWidth ?? fallbackSize.Width;
        var height = normalized.WindowHeight ?? fallbackSize.Height;

        PixelPoint? position = null;
        if (normalized.WindowX is { } x && normalized.WindowY is { } y)
        {
            var candidate = new PixelPoint((int)Math.Round(x), (int)Math.Round(y));
            var rect = new PixelRect(
                candidate,
                new PixelSize((int)Math.Round(width), (int)Math.Round(height)));
            if (IsPlacementVisible(rect, workingAreas))
            {
                position = candidate;
            }
        }

        return new PlacementPlan(
            normalized.WindowWidth,
            normalized.WindowHeight,
            position,
            normalized.WindowMaximized);
    }

    public static void Apply(Window window, UiPreferences preferences, IReadOnlyList<Screen> screens)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(screens);

        var plan = Resolve(
            preferences,
            new Size(window.Width, window.Height),
            screens.Select(screen => screen.WorkingArea));

        if (plan.Width is { } width)
        {
            window.Width = width;
        }

        if (plan.Height is { } height)
        {
            window.Height = height;
        }

        if (plan.Position is { } position)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = position;
        }

        if (plan.Maximized)
        {
            window.WindowState = WindowState.Maximized;
        }
    }

    public static UiPreferences Capture(
        UiPreferences current,
        PixelPoint normalPosition,
        Size normalClientSize,
        WindowState windowState)
    {
        ArgumentNullException.ThrowIfNull(current);

        var maximized = windowState == WindowState.Maximized;
        return current with
        {
            WindowX = normalPosition.X,
            WindowY = normalPosition.Y,
            WindowWidth = normalClientSize.Width,
            WindowHeight = normalClientSize.Height,
            WindowMaximized = maximized
        };
    }
}
