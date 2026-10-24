namespace StepInDev.Quiz.Application.Quizzes;

public static class MarkScale
{
    public static string? Resolve(int percentage, MarkScalePreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        if (!preferences.Enabled)
        {
            return null;
        }

        if (preferences.Bands.Count == 0)
        {
            return null;
        }

        var pct = Math.Clamp(percentage, MarkScalePreferences.MinPercent, MarkScalePreferences.MaxPercent);
        string? label = null;
        foreach (var band in preferences.Bands)
        {
            if (pct < band.FromPercentInclusive)
            {
                break;
            }

            label = band.Label;
        }

        return label;
    }
}
