namespace StepInDev.Quiz.Application.Quizzes;

public sealed record MarkScalePreferences(bool Enabled, IReadOnlyList<MarkScaleBand> Bands)
{
    public const bool DefaultEnabled = true;

    public const int MinPercent = 0;

    public const int MaxPercent = 100;

    /// <summary>
    /// Starter 0–10 scale covering 0–100% (editable; not a UI preset picker).
    /// </summary>
    public static MarkScalePreferences Empty { get; } = new(
        DefaultEnabled,
        [
            new MarkScaleBand(0, 19, "0"),
            new MarkScaleBand(20, 29, "1"),
            new MarkScaleBand(30, 39, "2"),
            new MarkScaleBand(40, 49, "3"),
            new MarkScaleBand(50, 59, "4"),
            new MarkScaleBand(60, 69, "5"),
            new MarkScaleBand(70, 75, "6"),
            new MarkScaleBand(76, 81, "7"),
            new MarkScaleBand(82, 87, "8"),
            new MarkScaleBand(88, 93, "9"),
            new MarkScaleBand(94, 100, "10")
        ]);

    public MarkScalePreferences Normalized()
    {
        var bands = new List<MarkScaleBand>(Bands.Count);
        foreach (var band in Bands)
        {
            var label = band.Label?.Trim() ?? string.Empty;
            if (label.Length == 0)
            {
                continue;
            }

            var min = Math.Clamp(band.MinPercentInclusive, MinPercent, MaxPercent);
            var max = Math.Clamp(band.MaxPercentInclusive, MinPercent, MaxPercent);
            if (min > max)
            {
                (min, max) = (max, min);
            }

            bands.Add(new MarkScaleBand(min, max, label));
        }

        bands.Sort(static (left, right) =>
        {
            var byMin = left.MinPercentInclusive.CompareTo(right.MinPercentInclusive);
            return byMin != 0 ? byMin : left.MaxPercentInclusive.CompareTo(right.MaxPercentInclusive);
        });

        return new MarkScalePreferences(Enabled, bands);
    }

    /// <summary>
    /// Throws if any two inclusive ranges overlap. Call after <see cref="Normalized"/>.
    /// </summary>
    public void EnsureNoOverlaps()
    {
        for (var i = 1; i < Bands.Count; i++)
        {
            var previous = Bands[i - 1];
            var current = Bands[i];
            if (current.MinPercentInclusive <= previous.MaxPercentInclusive)
            {
                throw new InvalidOperationException(
                    "Диапазоны процентов не должны пересекаться. Исправьте границы и сохраните снова.");
            }
        }
    }

    /// <summary>
    /// Throws when the scale is enabled but has no bands after normalization.
    /// </summary>
    public void EnsureBandsWhenEnabled()
    {
        if (Enabled && Bands.Count == 0)
        {
            throw new InvalidOperationException(
                "Добавьте хотя бы один диапазон с подписью оценки, либо выключите показ оценки.");
        }
    }

    /// <summary>
    /// Normalize, then reject overlapping ranges and an enabled empty scale.
    /// </summary>
    public MarkScalePreferences NormalizedAndValidated()
    {
        var normalized = Normalized();
        normalized.EnsureNoOverlaps();
        normalized.EnsureBandsWhenEnabled();
        return normalized;
    }
}
