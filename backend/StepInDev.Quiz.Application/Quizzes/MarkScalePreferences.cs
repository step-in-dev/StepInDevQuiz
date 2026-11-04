namespace StepInDev.Quiz.Application.Quizzes;

public sealed record MarkScalePreferences(bool Enabled, IReadOnlyList<MarkScaleBand> Bands)
{
    public const bool DefaultEnabled = true;

    public const int MinPercent = 0;

    public const int MaxPercent = 100;

    /// <summary>Minimum bands when the scale is enabled (a single band is not a scale).</summary>
    public const int MinBandCount = 2;

    /// <summary>Maximum distinct integer thresholds in 0–100 inclusive.</summary>
    public const int MaxBandCount = MaxPercent - MinPercent + 1;

    public const int LabelMaxLength = 20;

    /// <summary>
    /// Starter school-style scale covering 0–100% (editable; not a UI preset picker).
    /// </summary>
    public static MarkScalePreferences Empty { get; } = new(
        DefaultEnabled,
        [
            new MarkScaleBand(0, "0"),
            new MarkScaleBand(1, "3"),
            new MarkScaleBand(31, "4"),
            new MarkScaleBand(41, "5"),
            new MarkScaleBand(51, "6"),
            new MarkScaleBand(64, "7"),
            new MarkScaleBand(74, "8"),
            new MarkScaleBand(84, "9"),
            new MarkScaleBand(94, "10")
        ]);

    /// <summary>
    /// Inclusive min/max for threshold at <paramref name="index"/> in a scale of
    /// <paramref name="bandCount"/> bands so the sequence can stay strictly increasing in 0–100.
    /// Index 0 is always fixed at <see cref="MinPercent"/>.
    /// </summary>
    public static (int Min, int Max) FeasibleFromRange(int index, int bandCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bandCount);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, bandCount);

        if (index == 0)
        {
            return (MinPercent, MinPercent);
        }

        var min = index;
        var max = MaxPercent - (bandCount - 1 - index);
        return (min, max);
    }

    /// <summary>
    /// Clamps <paramref name="value"/> into the feasible window for <paramref name="index"/>,
    /// writes it, then cascades neighbors so thresholds stay strictly increasing with index 0 fixed at 0.
    /// </summary>
    public static void ApplyFromEdit(IList<int> froms, int index, int value)
    {
        ArgumentNullException.ThrowIfNull(froms);
        TrimToMaxBandCount(froms);
        if (froms.Count == 0)
        {
            return;
        }

        if (index < 0 || index >= froms.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        froms[0] = MinPercent;
        if (index == 0)
        {
            RepairThresholds(froms);
            return;
        }

        var (minAllowed, maxAllowed) = FeasibleFromRange(index, froms.Count);
        froms[index] = Math.Clamp(value, minAllowed, maxAllowed);
        CascadeForward(froms, index);
        CascadeBackward(froms, index);
        froms[0] = MinPercent;
    }

    /// <summary>
    /// Forces index 0 to 0 and cascades so the sequence is strictly increasing within 0–100.
    /// </summary>
    public static void RepairThresholds(IList<int> froms)
    {
        ArgumentNullException.ThrowIfNull(froms);
        TrimToMaxBandCount(froms);
        if (froms.Count == 0)
        {
            return;
        }

        froms[0] = MinPercent;
        for (var i = 1; i < froms.Count; i++)
        {
            var (minAllowed, maxAllowed) = FeasibleFromRange(i, froms.Count);
            froms[i] = Math.Clamp(froms[i], minAllowed, maxAllowed);
            if (froms[i] <= froms[i - 1])
            {
                froms[i] = Math.Min(maxAllowed, froms[i - 1] + 1);
            }
        }

        CascadeBackward(froms, froms.Count - 1);
        froms[0] = MinPercent;
    }

    private static void TrimToMaxBandCount(IList<int> froms)
    {
        while (froms.Count > MaxBandCount)
        {
            froms.RemoveAt(froms.Count - 1);
        }
    }

    public MarkScalePreferences Normalized()
    {
        var labeled = new List<(int From, string Label)>(Bands.Count);
        foreach (var band in Bands)
        {
            var label = band.Label?.Trim() ?? string.Empty;
            if (label.Length == 0)
            {
                continue;
            }

            if (label.Length > LabelMaxLength)
            {
                label = label[..LabelMaxLength];
            }

            var from = Math.Clamp(band.FromPercentInclusive, MinPercent, MaxPercent);
            labeled.Add((from, label));
        }

        labeled.Sort(static (left, right) => left.From.CompareTo(right.From));

        if (labeled.Count > MaxBandCount)
        {
            labeled.RemoveRange(MaxBandCount, labeled.Count - MaxBandCount);
        }

        var froms = labeled.Select(static item => item.From).ToList();
        RepairThresholds(froms);

        var bands = new List<MarkScaleBand>(froms.Count);
        for (var i = 0; i < froms.Count; i++)
        {
            bands.Add(new MarkScaleBand(froms[i], labeled[i].Label));
        }

        return new MarkScalePreferences(Enabled, bands);
    }

    /// <summary>
    /// Throws if thresholds are not a valid contiguous scale. Call after <see cref="Normalized"/>.
    /// </summary>
    public void EnsureValidThresholds()
    {
        if (Bands.Count == 0)
        {
            return;
        }

        if (Bands[0].FromPercentInclusive != MinPercent)
        {
            throw new InvalidOperationException(
                "Пороги шкалы отметок некорректны. Первый порог должен быть 0%.");
        }

        for (var i = 0; i < Bands.Count; i++)
        {
            var from = Bands[i].FromPercentInclusive;
            if (from < MinPercent || from > MaxPercent)
            {
                throw new InvalidOperationException(
                    "Пороги шкалы отметок некорректны. Значения должны быть от 0 до 100.");
            }

            if (i > 0 && from <= Bands[i - 1].FromPercentInclusive)
            {
                throw new InvalidOperationException(
                    "Пороги шкалы отметок некорректны. Пороги должны строго возрастать.");
            }
        }
    }

    /// <summary>
    /// Throws when the scale is enabled but has fewer than <see cref="MinBandCount"/> bands after normalization.
    /// </summary>
    public void EnsureBandsWhenEnabled()
    {
        if (Enabled && Bands.Count < MinBandCount)
        {
            throw new InvalidOperationException(
                "Добавьте хотя бы два диапазона с подписью отметки, либо выключите показ отметки.");
        }
    }

    /// <summary>
    /// Normalize, then reject invalid thresholds and an enabled scale with fewer than
    /// <see cref="MinBandCount"/> bands.
    /// </summary>
    public MarkScalePreferences NormalizedAndValidated()
    {
        var normalized = Normalized();
        normalized.EnsureValidThresholds();
        normalized.EnsureBandsWhenEnabled();
        return normalized;
    }

    /// <summary>
    /// Inclusive upper bound for band at <paramref name="index"/> given sorted thresholds.
    /// </summary>
    public static int ToPercentInclusive(IReadOnlyList<int> froms, int index)
    {
        ArgumentNullException.ThrowIfNull(froms);
        if (index < 0 || index >= froms.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return index + 1 < froms.Count ? froms[index + 1] - 1 : MaxPercent;
    }

    private static void CascadeForward(IList<int> froms, int fromIndex)
    {
        for (var j = fromIndex + 1; j < froms.Count; j++)
        {
            var (_, maxAllowed) = FeasibleFromRange(j, froms.Count);
            if (froms[j] <= froms[j - 1])
            {
                froms[j] = Math.Min(maxAllowed, froms[j - 1] + 1);
            }
        }
    }

    private static void CascadeBackward(IList<int> froms, int fromIndex)
    {
        for (var j = Math.Min(fromIndex, froms.Count - 1) - 1; j >= 1; j--)
        {
            var (minAllowed, _) = FeasibleFromRange(j, froms.Count);
            if (froms[j] >= froms[j + 1])
            {
                froms[j] = Math.Max(minAllowed, froms[j + 1] - 1);
            }
        }
    }
}
