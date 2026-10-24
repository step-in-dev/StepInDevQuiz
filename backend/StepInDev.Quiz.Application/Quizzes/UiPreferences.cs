namespace StepInDev.Quiz.Application.Quizzes;

public sealed record UiPreferences(
    double TreePaneWidth,
    int Port = 38471,
    bool StartWebServerOnLaunch = true,
    double? WindowX = null,
    double? WindowY = null,
    double? WindowWidth = null,
    double? WindowHeight = null,
    bool WindowMaximized = false,
    double AttemptsNameColumnWidth = 200)
{
    public const double DefaultTreePaneWidth = 280;

    public const double MinTreePaneWidth = 160;

    public const double MaxTreePaneWidth = 700;

    public const double DefaultAttemptsNameColumnWidth = 200;

    public const double MinAttemptsNameColumnWidth = 100;

    public const double MaxAttemptsNameColumnWidth = 480;

    public const int DefaultPort = 38471;

    public const int MinPort = 1;

    public const int MaxPort = 65535;

    public const bool DefaultStartWebServerOnLaunch = true;

    public const double MinWindowWidth = 900;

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

        var nameWidth = AttemptsNameColumnWidth;
        if (double.IsNaN(nameWidth) || double.IsInfinity(nameWidth) || nameWidth <= 0)
        {
            nameWidth = DefaultAttemptsNameColumnWidth;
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
            WindowMaximized,
            Math.Clamp(nameWidth, MinAttemptsNameColumnWidth, MaxAttemptsNameColumnWidth));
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
