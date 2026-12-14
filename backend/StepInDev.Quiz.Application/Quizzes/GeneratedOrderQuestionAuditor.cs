using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record OrderQuestionAuditOptions(
    IProgress<LlmToolActivity>? ToolProgress = null,
    string? TeacherInstructions = null,
    IReadOnlyList<QuestionContent?>? SourceByIndex = null,
    Func<int, QuestionContent, bool>? AcceptRewrite = null);

internal static class GeneratedOrderQuestionAuditor
{
    private static readonly JsonTypeInfo<List<OrderAuditRequestItem>> RequestListTypeInfo =
        CreateRequestListTypeInfo();

    private static JsonTypeInfo<List<OrderAuditRequestItem>> CreateRequestListTypeInfo()
    {
        var options = new JsonSerializerOptions(OrderQuestionAuditJsonContext.Default.Options)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return (JsonTypeInfo<List<OrderAuditRequestItem>>)
            options.GetTypeInfo(typeof(List<OrderAuditRequestItem>));
    }

    public static async Task<IReadOnlyList<QuestionContent>> AuditAsync(
        IReadOnlyList<QuestionContent> questions,
        ILlmChatClient chatClient,
        LlmSettings settings,
        OrderQuestionAuditOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(questions);

        var orderSlots = new List<(int QuestionIndex, QuestionContent Question)>();
        for (var index = 0; index < questions.Count; index++)
        {
            var question = questions[index];
            if (question.Type == QuestionType.Order
                && string.IsNullOrWhiteSpace(question.ImageId))
            {
                orderSlots.Add((index, question));
            }
        }

        if (orderSlots.Count == 0)
        {
            return questions;
        }

        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(settings);

        try
        {
            var configured = settings.Normalized();
            var payload = new List<OrderAuditRequestItem>(orderSlots.Count);
            for (var orderIndex = 0; orderIndex < orderSlots.Count; orderIndex++)
            {
                var (questionIndex, question) = orderSlots[orderIndex];
                var source = SourceAt(options?.SourceByIndex, questionIndex);
                payload.Add(new OrderAuditRequestItem(
                    orderIndex + 1,
                    question.Prompt,
                    question.Choices.Select(choice => choice.Text).ToList(),
                    source?.Prompt,
                    source is null
                        ? null
                        : source.Choices.Select(choice => choice.Text).ToList()));
            }

            options?.ToolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.CheckingOrder));
            var content = await chatClient.CompleteJsonAsync(
                BuildSystemPrompt(options?.TeacherInstructions),
                BuildUserPrompt(payload),
                configured,
                new LlmChatCallOptions(ReasoningEffort: LlmReasoningEffort.Low),
                cancellationToken);

            return ApplyResults(questions, orderSlots, content, options?.AcceptRewrite);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return questions;
        }
    }

    internal static string BuildSystemPrompt(string? teacherInstructions)
    {
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        return $$"""
            You audit school Order questions for a unique correct order. Reply with a json object only. Do not wrap it in markdown.

            For each question, check every adjacent pair of steps (i, i + 1) and any other permutation. If swapping or reordering steps still satisfies the prompt — independent unnamed `input()` calls, commutative arithmetic, independent initializations, or unordered procedure or GUI steps — mark it ambiguous.

            When ambiguous is false, return only number and ambiguous. When ambiguous is true, rewrite prompt and choices (3 to 5 single-line steps) so exactly one order is valid. Keep the same topic, difficulty, language, step count, and constructs already used in the question; do not introduce new syntax or tools. When sourcePrompt or sourceSteps are present, do not rewrite back to that source question.

            JSON shape:
            {
              "results": [
                { "number": 1, "ambiguous": false },
                {
                  "number": 2,
                  "ambiguous": true,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": "...",
                  "choices": [
                    { "text": "..." },
                    { "text": "..." },
                    { "text": "..." }
                  ]
                }
              ]
            }

            {{GeneratedQuizWritingRules.SharedStyle}}
            {{GeneratedQuizWritingRules.OrderStyle}}{{teacherBlock}}
            """;
    }

    private static string BuildUserPrompt(List<OrderAuditRequestItem> payload)
    {
        var json = JsonSerializer.Serialize(payload, RequestListTypeInfo);
        return $"""
            Audit the Order questions below. Return a json object with a results array. Use the same number as in this list.

            {json}
            """;
    }

    private static IReadOnlyList<QuestionContent> ApplyResults(
        IReadOnlyList<QuestionContent> questions,
        List<(int QuestionIndex, QuestionContent Question)> orderSlots,
        string? content,
        Func<int, QuestionContent, bool>? acceptRewrite)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return questions;
        }

        var json = GeneratedQuizParser.StripMarkdownFence(content);
        var document = JsonSerializer.Deserialize(
            json,
            OrderQuestionAuditJsonContext.Default.OrderAuditResponseDocument);
        if (document?.Results is null || document.Results.Count == 0)
        {
            return questions;
        }

        QuestionContent[]? rewritten = null;
        foreach (var result in document.Results)
        {
            if (result is null
                || !result.Ambiguous
                || result.Number < 1
                || result.Number > orderSlots.Count)
            {
                continue;
            }

            var (questionIndex, original) = orderSlots[result.Number - 1];
            if (!TryRewrite(result, original, questionIndex, out var candidate))
            {
                continue;
            }

            if (acceptRewrite is not null && !acceptRewrite(questionIndex, candidate))
            {
                continue;
            }

            rewritten ??= [.. questions];
            rewritten[questionIndex] = candidate;
        }

        return rewritten ?? questions;
    }

    private static bool TryRewrite(
        OrderAuditResultDocument result,
        QuestionContent original,
        int questionIndex,
        out QuestionContent rewritten)
    {
        rewritten = original;
        var prompt = result.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            return false;
        }

        try
        {
            var steps = GeneratedQuizParser.ToOrderSteps(result.Choices ?? [], questionIndex);
            rewritten = original with
            {
                Id = Guid.NewGuid(),
                Prompt = prompt,
                AcceptedAnswer = string.Empty,
                Choices = steps
            };
            return true;
        }
        catch (QuizGenerationException)
        {
            return false;
        }
    }

    private static QuestionContent? SourceAt(
        IReadOnlyList<QuestionContent?>? sourceByIndex,
        int questionIndex)
    {
        if (sourceByIndex is null
            || (uint)questionIndex >= (uint)sourceByIndex.Count)
        {
            return null;
        }

        return sourceByIndex[questionIndex];
    }
}
