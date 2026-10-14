namespace StepInDev.Quiz.Application.Quizzes;

public sealed record UiPreferences(
    double TreePaneWidth,
    int Port = 38471,
    bool StartWebServerOnLaunch = true)
{
    public const double DefaultTreePaneWidth = 280;

    public const double MinTreePaneWidth = 160;

    public const double MaxTreePaneWidth = 900;

    public const int DefaultPort = 38471;

    public const int MinPort = 1;

    public const int MaxPort = 65535;

    public const bool DefaultStartWebServerOnLaunch = true;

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
            StartWebServerOnLaunch);
    }
}
