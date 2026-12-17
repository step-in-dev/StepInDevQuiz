using System.Text;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizQuestionAdditionPrompt
{
    internal const int ExistingQuestionsBlockLimit = 12_000;
    internal const int PromptPreviewLimit = 280;
    internal const int KeyPreviewLimit = 120;

    internal const string DedupAudienceRule =
        "- The user message lists the existing quiz title and existing questions. Match their language, terminology, and notation. Do not repeat or paraphrase existing questions, and do not reveal answers to any existing question in new prompts, choices, or matching pairs.";

    internal static IReadOnlyList<QuestionContent> GetUsableQuestions(QuizContent quiz)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        return quiz.Questions
            .Where(question => !string.IsNullOrWhiteSpace(question.Prompt))
            .ToList();
    }

    internal static string BuildSystemPrompt(
        bool hasMaterials = false,
        string? teacherInstructions = null,
        bool assignPoints = true,
        bool matchingAtMostOnce = true) =>
        QuizGenerationService.BuildSystemPrompt(
            hasMaterials,
            teacherInstructions,
            assignPoints,
            includeTitle: false,
            extraAudienceRule: DedupAudienceRule,
            matchingAtMostOnce: matchingAtMostOnce);

    internal static string BuildUserPrompt(
        QuizQuestionAdditionRequest request,
        IReadOnlyList<QuestionContent> usableQuestions,
        int questionCount,
        MaterialSession materialSession,
        QuizGenerationQuestionTypes alreadyPresentOnceTypes)
    {
        ArgumentNullException.ThrowIfNull(request);
        var prompt = request.Prompt?.Trim() ?? string.Empty;
        var focus = prompt.Length == 0
            ? "(none — continue the existing quiz's topic and language with fresh questions covering untested aspects)"
            : prompt;
        var trailing = $"""
            {FormatExistingQuizContext(request.ExistingQuiz, usableQuestions, request.AssignPoints)}
            Additional focus from the teacher:
            {focus}
            """;
        var selectedTypes = request.QuestionTypes & QuizGenerationQuestionTypes.All;
        return QuizGenerationService.ComposeUserPrompt(
            new QuizGenerationUserPromptSpec(
                request.Difficulty,
                QuizQuestionPlan.TypesAnnouncedInUserPrompt(selectedTypes, alreadyPresentOnceTypes),
                questionCount,
                materialSession.HasMaterials,
                request.AssignPoints,
                materialSession.InlineFileList),
            QuizQuestionPlan.BuildQuestionPlan(
                questionCount,
                selectedTypes,
                alreadyPresentOnceTypes,
                request.Difficulty,
                request.AssignPoints),
            trailing);
    }

    internal static string FormatExistingQuizContext(
        QuizContent existingQuiz,
        IReadOnlyList<QuestionContent> usableQuestions,
        bool includePoints = false)
    {
        ArgumentNullException.ThrowIfNull(existingQuiz);
        ArgumentNullException.ThrowIfNull(usableQuestions);

        var builder = new StringBuilder();
        var title = existingQuiz.Title?.Trim() ?? string.Empty;
        if (title.Length > 0)
        {
            builder.Append("Existing quiz title: ").Append(title);
        }

        if (usableQuestions.Count == 0)
        {
            return builder.ToString();
        }

        if (builder.Length > 0)
        {
            builder.Append('\n');
        }

        builder.Append("Existing questions:");
        var questionsStart = builder.Length;
        var omitted = 0;
        for (var index = 0; index < usableQuestions.Count; index++)
        {
            var line = FormatExistingQuestionLine(index + 1, usableQuestions[index], includePoints);
            var remaining = usableQuestions.Count - index;
            if (index > 0
                && builder.Length - questionsStart + line.Length + 1 + OmittedNoteLength(remaining)
                    > ExistingQuestionsBlockLimit)
            {
                omitted = remaining;
                break;
            }

            builder.Append('\n').Append(line);
        }

        if (omitted > 0)
        {
            builder.Append("\n... (")
                .Append(omitted)
                .Append(" more existing questions omitted for brevity).");
        }

        return builder.ToString();
    }

    private static int OmittedNoteLength(int remaining) =>
        $"\n... ({remaining} more existing questions omitted for brevity).".Length;

    private static string FormatExistingQuestionLine(int number, QuestionContent question, bool includePoints)
    {
        var typeName = GeneratedQuizParser.ToJsonTypeName(question.Type);
        var imageTag = string.IsNullOrWhiteSpace(question.ImageId) ? string.Empty : " [with image]";
        var prompt = Truncate(question.Prompt ?? string.Empty, PromptPreviewLimit);
        var key = FormatKeySummary(question);
        var keySuffix = key.Length == 0 ? string.Empty : " | " + key;
        var unit = question.Points == 1 ? "pt" : "pts";
        var pointsPrefix = includePoints
            ? $"[{question.Points} {unit}] "
            : string.Empty;
        return $"{number}. {pointsPrefix}{typeName}{imageTag}: {prompt}{keySuffix}";
    }

    private static string FormatKeySummary(QuestionContent question)
    {
        return question.Type switch
        {
            QuestionType.SingleChoice or QuestionType.MultipleChoice => FormatCorrectKey(question),
            QuestionType.OpenText =>
                Truncate(question.AcceptedAnswer ?? string.Empty, KeyPreviewLimit),
            QuestionType.Order => FormatOrderKey(question),
            QuestionType.Matching => Truncate(JoinMatchingTerms(question), KeyPreviewLimit),
            _ => string.Empty
        };
    }

    private static string FormatCorrectKey(QuestionContent question)
    {
        var correct = JoinCorrectChoices(question);
        return correct.Length == 0 ? string.Empty : "correct: " + Truncate(correct, KeyPreviewLimit);
    }

    private static string JoinCorrectChoices(QuestionContent question) =>
        string.Join("; ", question.Choices
            .Where(choice => choice.IsCorrect)
            .Select(choice => choice.Text?.Trim() ?? string.Empty)
            .Where(text => text.Length > 0));

    private static string JoinMatchingTerms(QuestionContent question) =>
        string.Join(", ", question.Choices
            .Select(choice => choice.Text?.Trim() ?? string.Empty)
            .Where(text => text.Length > 0));

    private static string FormatOrderKey(QuestionContent question)
    {
        var steps = question.Choices
            .Select(choice => choice.Text?.Trim() ?? string.Empty)
            .Where(text => text.Length > 0)
            .ToList();
        if (steps.Count == 0)
        {
            return string.Empty;
        }

        var joined = string.Join(" → ", steps);
        if (joined.Length <= KeyPreviewLimit)
        {
            return $"{steps.Count} steps: {joined}";
        }

        return Truncate($"{steps.Count} steps: {steps[0]} … {steps[^1]}", KeyPreviewLimit);
    }

    private static string Truncate(string text, int maxLength)
    {
        var trimmed = text.Trim();
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        return trimmed[..maxLength].TrimEnd() + "…";
    }
}
