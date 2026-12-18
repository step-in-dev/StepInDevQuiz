using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class QuestionClipboard
{
    /// <summary>Max prompt characters shown in clipboard preview before truncation.</summary>
    internal const int PreviewMaxLength = 40;

    public static QuestionContent CloneWithNewIds(QuestionContent source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new QuestionContent(
            Guid.NewGuid(),
            source.Prompt ?? string.Empty,
            source.Type,
            source.AcceptedAnswer ?? string.Empty,
            source.Choices
                .Select(choice => new ChoiceContent(
                    Guid.NewGuid(),
                    choice.Text ?? string.Empty,
                    choice.IsCorrect,
                    choice.Match ?? string.Empty))
                .ToList(),
            source.Points,
            source.ImageId,
            source.OpenTextRule);
    }

    public static string FormatPreview(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var prompt = (content.Prompt ?? string.Empty).ReplaceLineEndings(" ").Trim();
        if (prompt.Length == 0)
        {
            return "без формулировки";
        }

        if (prompt.Length <= PreviewMaxLength)
        {
            return $"«{prompt}»";
        }

        return $"«{prompt[..(PreviewMaxLength - 1)]}…»";
    }
}
