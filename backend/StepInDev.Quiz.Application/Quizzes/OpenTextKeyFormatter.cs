using System.Globalization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static class OpenTextKeyFormatter
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public static string Format(string? primary, OpenTextRule? rule)
    {
        var text = primary ?? string.Empty;
        if (rule is null)
        {
            return text;
        }

        if (rule.Mode == OpenTextMode.Numeric && rule.NumericTolerance is > 0m)
        {
            text += $" (± {rule.NumericTolerance.Value.ToString(Russian)})";
        }

        var extras = (rule.AdditionalAcceptedAnswers ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToList();
        if (extras.Count > 0)
        {
            text += $" (также: {string.Join(", ", extras)})";
        }

        return text;
    }
}
