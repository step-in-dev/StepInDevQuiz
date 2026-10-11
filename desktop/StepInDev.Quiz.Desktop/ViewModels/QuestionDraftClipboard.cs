using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class QuestionDraftClipboard
{
    public static QuestionDraft CloneWithNewIds(QuestionDraft source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new QuestionDraft(
            Guid.NewGuid(),
            source.Prompt ?? string.Empty,
            source.Type,
            source.AcceptedAnswer ?? string.Empty,
            source.Choices
                .Select(choice => new ChoiceDraft(
                    Guid.NewGuid(),
                    choice.Text ?? string.Empty,
                    choice.IsCorrect,
                    choice.Match ?? string.Empty))
                .ToList());
    }

    public static string FormatPreview(QuestionDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var prompt = (draft.Prompt ?? string.Empty).ReplaceLineEndings(" ").Trim();
        if (prompt.Length == 0)
        {
            return "без формулировки";
        }

        const int maxLength = 40;
        if (prompt.Length <= maxLength)
        {
            return $"«{prompt}»";
        }

        return $"«{prompt[..(maxLength - 1)]}…»";
    }
}
