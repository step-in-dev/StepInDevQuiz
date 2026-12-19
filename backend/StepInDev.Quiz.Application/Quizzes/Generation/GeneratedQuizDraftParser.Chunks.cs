using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static partial class GeneratedQuizDraftParser
{
    internal static IReadOnlyList<QuizAuditDraftSlot> ParseChunkDraft(
        string? content,
        int globalStartIndex,
        int expectedCount,
        bool assignPoints)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        var document = GeneratedQuizParser.DeserializeDocument(content);
        if (document.Questions is null || document.Questions.Count != expectedCount)
        {
            throw new QuizGenerationException(
                $"Фрагмент должен содержать ровно {expectedCount} вопрос(ов).");
        }

        var slots = new List<QuizAuditDraftSlot>(expectedCount);
        for (var index = 0; index < expectedCount; index++)
        {
            slots.Add(ParseQuizSlot(document.Questions[index], globalStartIndex + index, assignPoints));
        }

        if (slots.Count > 0 && slots.All(slot => slot.TargetType is null))
        {
            var firstError = slots
                .Select(slot => slot.ValidationError)
                .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
            throw new QuizGenerationException(firstError ?? EmptyQuizDraftMessage);
        }

        return slots;
    }

    internal static (string Title, IReadOnlyList<(int Index, QuizAuditDraftSlot Slot)> Slots) ParseVariantChunkDraft(
        string? content,
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> chunkTextSlots,
        bool expectTitle)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        var document = GeneratedQuizParser.DeserializeDocument(content);
        var title = document.Title?.Trim() ?? string.Empty;
        if (expectTitle && title.Length == 0)
        {
            title = QuizVariantTitle.BaseTitle(source.Title);
        }

        if (document.Questions is null || document.Questions.Count != chunkTextSlots.Count)
        {
            throw new QuizGenerationException(
                $"Фрагмент варианта должен содержать ровно {chunkTextSlots.Count} вопрос(ов) без изображения.");
        }

        var slots = new List<(int Index, QuizAuditDraftSlot Slot)>(chunkTextSlots.Count);
        for (var i = 0; i < chunkTextSlots.Count; i++)
        {
            var (sourceIndex, sourceQuestion) = chunkTextSlots[i];
            slots.Add((sourceIndex, ParseVariantSlot(document.Questions[i], sourceIndex, sourceQuestion)));
        }

        return (title, slots);
    }
}
