using System.Collections.ObjectModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class AttemptRowListReconciler
{
    public static List<QuizAttemptRowViewModel> BuildNextRows(
        ObservableCollection<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizAttemptSummary> ordered,
        Func<MarkScaleContent?> markScale)
    {
        // Last-wins if a bad payload somehow repeats an attempt id — avoid throwing inside the poll lock.
        var existingById = new Dictionary<Guid, QuizAttemptRowViewModel>();
        foreach (var row in attempts)
        {
            existingById[row.Id] = row;
        }

        var next = new List<QuizAttemptRowViewModel>(ordered.Count);
        foreach (var summary in ordered)
        {
            if (existingById.TryGetValue(summary.Id, out var existing)
                && (existing.Matches(summary) || existing.TryApplyOpenedProgress(summary)))
            {
                next.Add(existing);
                continue;
            }

            next.Add(new QuizAttemptRowViewModel(summary, markScale));
        }

        return next;
    }

    public static bool ApplyDiff(
        ObservableCollection<QuizAttemptRowViewModel> attempts,
        List<QuizAttemptRowViewModel> next)
    {
        for (var i = 0; i < next.Count; i++)
        {
            next[i].IsAlternateRow = (i & 1) == 1;
        }

        if (attempts.Count == next.Count
            && attempts.Zip(next, ReferenceEquals).All(same => same))
        {
            return false;
        }

        var shared = Math.Min(attempts.Count, next.Count);
        for (var i = 0; i < shared; i++)
        {
            if (!ReferenceEquals(attempts[i], next[i]))
            {
                attempts[i] = next[i];
            }
        }

        for (var i = shared; i < next.Count; i++)
        {
            attempts.Add(next[i]);
        }

        while (attempts.Count > next.Count)
        {
            attempts.RemoveAt(attempts.Count - 1);
        }

        return true;
    }
}
