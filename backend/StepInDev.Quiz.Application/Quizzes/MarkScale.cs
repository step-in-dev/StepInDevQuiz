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

        var pct = Math.Clamp(percentage, MarkScalePreferences.MinPercent, MarkScalePreferences.MaxPercent);
        foreach (var band in preferences.Bands)
        {
            if (pct >= band.MinPercentInclusive && pct <= band.MaxPercentInclusive)
            {
                return band.Label;
            }
        }

        return null;
    }
}
