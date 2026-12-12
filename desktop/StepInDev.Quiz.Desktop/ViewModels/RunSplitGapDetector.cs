namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Pure helper detecting a likely missed group split inside a single run:
/// a long break (≥ threshold) followed by at least
/// <see cref="MinAttemptsAfterGap"/> attempts. A single latecomer after a
/// break does not trigger a suggestion.
/// </summary>
internal static class RunSplitGapDetector
{
    internal static readonly TimeSpan DefaultGapThreshold = TimeSpan.FromMinutes(25);

    internal const int MinAttemptsAfterGap = 2;

    internal sealed record SplitGapSuggestion(
        Guid RunId,
        Guid PivotAttemptId,
        DateTimeOffset PivotOpenedAt,
        int MovedCount);

    internal static SplitGapSuggestion? Detect(
        Guid runId,
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        TimeSpan? threshold = null)
    {
        ArgumentNullException.ThrowIfNull(attempts);
        var ordered = attempts
            .Where(row => row.RunId == runId)
            .OrderBy(row => row.OpenedAt)
            .ThenBy(row => row.Id)
            .ToList();
        if (ordered.Count < MinAttemptsAfterGap + 1)
        {
            return null;
        }

        var gap = threshold ?? DefaultGapThreshold;
        for (var i = ordered.Count - MinAttemptsAfterGap; i >= 1; i--)
        {
            if (ordered[i].OpenedAt - ordered[i - 1].OpenedAt >= gap)
            {
                return new SplitGapSuggestion(
                    runId,
                    ordered[i].Id,
                    ordered[i].OpenedAt,
                    ordered.Count - i);
            }
        }

        return null;
    }
}
