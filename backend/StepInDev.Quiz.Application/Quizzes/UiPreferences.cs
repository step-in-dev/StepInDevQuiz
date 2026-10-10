namespace StepInDev.Quiz.Application.Quizzes;

public sealed record UiPreferences(double TreePaneWidth)
{
    public const double DefaultTreePaneWidth = 280;

    public const double MinTreePaneWidth = 160;

    public const double MaxTreePaneWidth = 900;

    public static UiPreferences Empty { get; } = new(DefaultTreePaneWidth);

    public UiPreferences Normalized()
    {
        var width = TreePaneWidth;
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
        {
            width = DefaultTreePaneWidth;
        }

        return new UiPreferences(Math.Clamp(width, MinTreePaneWidth, MaxTreePaneWidth));
    }
}
