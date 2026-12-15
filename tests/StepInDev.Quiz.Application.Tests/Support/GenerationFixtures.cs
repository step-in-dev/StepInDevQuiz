using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Support;

internal static class GenerationFixtures
{
    public static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");
    public static readonly string[] RepairStatusOnly = [LlmGenerationStatuses.Repairing];
    public static readonly string[] CheckingQuestionsStatusOnly = [LlmGenerationStatuses.CheckingQuestions];
    public static readonly string[] RepairThenCheckingQuestions =
        [LlmGenerationStatuses.Repairing, LlmGenerationStatuses.CheckingQuestions];

    public static QuizGenerationRequest Request(
        string prompt,
        int questionCount,
        QuizGenerationQuestionTypes questionTypes = QuizGenerationQuestionTypes.All,
        IReadOnlyList<MaterialSelection>? materials = null)
    {
        return new QuizGenerationRequest(
            prompt,
            questionCount,
            QuizGenerationDifficulty.OnLevel,
            questionTypes,
            materials);
    }

    public static string MixedTypesJson()
    {
        return """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "points": 2,
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false },
                    { "text": "1/4", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Select equivalent fractions.",
                  "type": "multiple-choice",
                  "points": 3,
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "3/6", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "3/4", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "points": 1,
                  "acceptedAnswer": "0.5"
                }
              ]
            }
            """;
    }

    public static string SingleChoiceJson()
    {
        return """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false },
                    { "text": "1/4", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
    }

    public static string OpenTextJson(string acceptedAnswer = "0.5")
    {
        return $$"""
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "acceptedAnswer": "{{acceptedAnswer}}"
                }
              ]
            }
            """;
    }

    public static string OrderQuestionJson(
        string prompt = "Put these steps in order so only the sky is inverted.",
        params string[] steps)
    {
        if (steps.Length == 0)
        {
            steps = ["Select the sky", "Choose the sky layer", "Choose Invert"];
        }

        var choices = string.Join(
            ",\n                    ",
            steps.Select(step => $"{{ \"text\": {System.Text.Json.JsonSerializer.Serialize(step)} }}"));
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        return $$"""
            {
              "title": "Layers",
              "questions": [
                {
                  "prompt": {{escapedPrompt}},
                  "type": "order",
                  "points": 1,
                  "choices": [
                    {{choices}}
                  ]
                }
              ]
            }
            """;
    }

    public static string OkAuditJson(params int[] numbers)
    {
        var effective = numbers.Length == 0 ? new[] { 1 } : numbers;
        var items = string.Join(
            ",\n    ",
            effective.Select(number => $"{{ \"number\": {number}, \"ok\": true }}"));
        return $$"""
            {
              "results": [
                {{items}}
              ]
            }
            """;
    }

    public static string FixedOrderAuditJson(int number, string prompt, params string[] steps)
    {
        var choices = string.Join(
            ",\n        ",
            steps.Select(step => $"{{ \"text\": {System.Text.Json.JsonSerializer.Serialize(step)} }}"));
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        return $$"""
            {
              "results": [
                {
                  "number": {{number}},
                  "ok": false,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": {{escapedPrompt}},
                  "choices": [
                    {{choices}}
                  ]
                }
              ]
            }
            """;
    }

    public static string FixedOpenTextAuditJson(
        int number,
        string prompt,
        string acceptedAnswer,
        string? openTextRuleJson = null)
    {
        var ruleFragment = openTextRuleJson is null
            ? string.Empty
            : $"\"openTextRule\": {openTextRuleJson},";
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        var escapedAnswer = System.Text.Json.JsonSerializer.Serialize(acceptedAnswer);
        return $$"""
            {
              "results": [
                {
                  "number": {{number}},
                  "ok": false,
                  "reason": "The prompt and the accepted answer do not match.",
                  "prompt": {{escapedPrompt}},
                  {{ruleFragment}}
                  "acceptedAnswer": {{escapedAnswer}}
                }
              ]
            }
            """;
    }

    public static string ChoiceThenOpenTextJson(string acceptedAnswer)
    {
        return $$"""
            {
              "title": "Mixed",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false },
                    { "text": "1/4", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "acceptedAnswer": "{{acceptedAnswer}}"
                }
              ]
            }
            """;
    }
}
