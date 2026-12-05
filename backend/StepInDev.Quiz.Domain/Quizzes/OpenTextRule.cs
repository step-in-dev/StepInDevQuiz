namespace StepInDev.Quiz.Domain.Quizzes;

public enum OpenTextMode
{
    Text = 0,
    Numeric = 1,
    ProgramOutput = 2
}

public sealed record OpenTextRule(
    OpenTextMode Mode = OpenTextMode.Text,
    bool CaseSensitive = false,
    bool IgnoreWhitespace = false,
    decimal? NumericTolerance = null,
    IReadOnlyList<string>? AdditionalAcceptedAnswers = null)
{
    public bool IsDefault =>
        Mode == OpenTextMode.Text
        && !CaseSensitive
        && !IgnoreWhitespace
        && NumericTolerance is null
        && (AdditionalAcceptedAnswers is null || AdditionalAcceptedAnswers.Count == 0);

    public OpenTextRule? NormalizeForStorage()
    {
        var scoped = this with
        {
            CaseSensitive = Mode == OpenTextMode.Text && CaseSensitive,
            IgnoreWhitespace = Mode == OpenTextMode.ProgramOutput && IgnoreWhitespace,
            NumericTolerance = Mode == OpenTextMode.Numeric ? NumericTolerance : null,
            AdditionalAcceptedAnswers = AdditionalAcceptedAnswers is { Count: > 0 } ? AdditionalAcceptedAnswers : null
        };
        return scoped.IsDefault ? null : scoped;
    }

    public IReadOnlyList<string> AllAcceptedAnswers(string primary)
    {
        if (AdditionalAcceptedAnswers is null || AdditionalAcceptedAnswers.Count == 0)
        {
            return [primary];
        }

        var answers = new List<string>(1 + AdditionalAcceptedAnswers.Count) { primary };
        answers.AddRange(AdditionalAcceptedAnswers);
        return answers;
    }

    public static bool ValuesEqual(OpenTextRule? left, OpenTextRule? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        if (left.Mode != right.Mode
            || left.CaseSensitive != right.CaseSensitive
            || left.IgnoreWhitespace != right.IgnoreWhitespace
            || left.NumericTolerance != right.NumericTolerance)
        {
            return false;
        }

        var leftExtras = left.AdditionalAcceptedAnswers;
        var rightExtras = right.AdditionalAcceptedAnswers;
        if (ReferenceEquals(leftExtras, rightExtras))
        {
            return true;
        }

        if (leftExtras is null || rightExtras is null || leftExtras.Count != rightExtras.Count)
        {
            return leftExtras is null or { Count: 0 } && rightExtras is null or { Count: 0 };
        }

        for (var i = 0; i < leftExtras.Count; i++)
        {
            if (!string.Equals(leftExtras[i], rightExtras[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public static int ValuesHash(OpenTextRule? rule)
    {
        if (rule is null)
        {
            return 0;
        }

        var hash = new HashCode();
        hash.Add(rule.Mode);
        hash.Add(rule.CaseSensitive);
        hash.Add(rule.IgnoreWhitespace);
        hash.Add(rule.NumericTolerance);
        if (rule.AdditionalAcceptedAnswers is not null)
        {
            foreach (var answer in rule.AdditionalAcceptedAnswers)
            {
                hash.Add(answer, StringComparer.Ordinal);
            }
        }

        return hash.ToHashCode();
    }

    public static OpenTextRule? Copy(OpenTextRule? rule)
    {
        if (rule is null)
        {
            return null;
        }

        IReadOnlyList<string>? extras = rule.AdditionalAcceptedAnswers is null
            ? null
            : [.. rule.AdditionalAcceptedAnswers];
        return rule with { AdditionalAcceptedAnswers = extras };
    }
}
