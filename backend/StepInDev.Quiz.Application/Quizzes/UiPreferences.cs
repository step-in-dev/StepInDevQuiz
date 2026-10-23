namespace StepInDev.Quiz.Application.Quizzes;

public sealed record UiPreferences(
    double TreePaneWidth,
    int Port = 38471,
    bool StartWebServerOnLaunch = true,
    double? WindowX = null,
    double? WindowY = null,
    double? WindowWidth = null,
    double? WindowHeight = null,
    bool WindowMaximized = false)
{
    public const double DefaultTreePaneWidth = 280;

    public const double MinTreePaneWidth = 160;

    public const double MaxTreePaneWidth = 900;

    public const int DefaultPort = 38471;

    public const int MinPort = 1;

    public const int MaxPort = 65535;

    public const bool DefaultStartWebServerOnLaunch = true;

    public const double MinWindowWidth = 800;

    public const double MinWindowHeight = 500;

    public const double MaxWindowWidth = 10000;

    public const double MaxWindowHeight = 10000;

    public static UiPreferences Empty { get; } = new(
        DefaultTreePaneWidth,
        DefaultPort,
        DefaultStartWebServerOnLaunch);

    public UiPreferences Normalized()
    {
        var width = TreePaneWidth;
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
        {
            width = DefaultTreePaneWidth;
        }

        var port = Port is < MinPort or > MaxPort ? DefaultPort : Port;

        return new UiPreferences(
            Math.Clamp(width, MinTreePaneWidth, MaxTreePaneWidth),
            port,
            StartWebServerOnLaunch,
            NormalizeCoordinate(WindowX),
            NormalizeCoordinate(WindowY),
            NormalizeSize(WindowWidth, MinWindowWidth, MaxWindowWidth),
            NormalizeSize(WindowHeight, MinWindowHeight, MaxWindowHeight),
            WindowMaximized);
    }

    private static double? NormalizeCoordinate(double? value)
    {
        if (value is null)
        {
            return null;
        }

        var number = value.Value;
        if (double.IsNaN(number) || double.IsInfinity(number))
        {
            return null;
        }

        return number;
    }

    private static double? NormalizeSize(double? value, double min, double max)
    {
        if (value is null)
        {
            return null;
        }

        var number = value.Value;
        if (double.IsNaN(number) || double.IsInfinity(number) || number <= 0)
        {
            return null;
        }

        return Math.Clamp(number, min, max);
    }
}
