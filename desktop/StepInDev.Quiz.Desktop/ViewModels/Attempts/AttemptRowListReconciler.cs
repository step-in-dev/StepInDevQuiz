using System.Collections.ObjectModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class AttemptRowListReconciler
{
    public static List<TRow> BuildNextRows<TRow, TSummary>(
        ObservableCollection<TRow> attempts,
        IReadOnlyList<TSummary> ordered,
        Func<TRow, Guid> rowId,
        Func<TSummary, Guid> summaryId,
        Func<TRow, TSummary, bool> tryReuse,
        Func<TSummary, TRow> create)
        where TRow : class
    {
        // Last-wins if a bad payload somehow repeats an attempt id — avoid throwing inside the poll lock.
        var existingById = new Dictionary<Guid, TRow>();
        foreach (var row in attempts)
        {
            existingById[rowId(row)] = row;
        }

        var next = new List<TRow>(ordered.Count);
        foreach (var summary in ordered)
        {
            if (existingById.TryGetValue(summaryId(summary), out var existing)
                && tryReuse(existing, summary))
            {
                next.Add(existing);
                continue;
            }

            next.Add(create(summary));
        }

        return next;
    }

    public static bool ApplyDiff<TRow>(
        ObservableCollection<TRow> attempts,
        List<TRow> next)
        where TRow : class
    {
        // IsAlternateRow is owned by the panel (per-group parity in «Все группы» mode).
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
