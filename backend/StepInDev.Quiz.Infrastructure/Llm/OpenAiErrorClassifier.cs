using System.ClientModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Llm;

internal static class OpenAiErrorClassifier
{
    private static readonly string[] DirectToolsUnsupportedPhrases =
    [
        "tool_choice",
        "tool_calls",
        "function calling",
        "unknown parameter: tools",
        "'tools'"
    ];

    private static readonly string[] ToolsUnsupportedQualifiers =
    [
        "unsupported",
        "not support",
        "unrecognized"
    ];

    public static QuizGenerationException ToolsUnsupported(Exception exception)
    {
        return new QuizGenerationException(
            "Этот провайдер не поддерживает инструменты. Выберите модель с вызовом функций или генерируйте без папки с материалами.",
            exception);
    }

    public static QuizGenerationException Wrap(Exception exception)
    {
        if (exception is QuizGenerationException generation)
        {
            return generation;
        }

        if (exception is ClientResultException client)
        {
            var detail = string.IsNullOrWhiteSpace(client.Message)
                ? "Провайдер отклонил запрос."
                : client.Message;
            return new QuizGenerationException(detail, client);
        }

        if (exception is TimeoutException or TaskCanceledException)
        {
            return new QuizGenerationException("Провайдер не ответил вовремя.", exception);
        }

        return new QuizGenerationException("Запрос к провайдеру не выполнен.", exception);
    }

    public static bool LooksLikeReasoningEffortUnsupported(ClientResultException exception)
    {
        var message = exception.Message ?? string.Empty;
        return message.Contains("reasoning_effort", StringComparison.OrdinalIgnoreCase);
    }

    public static bool LooksLikeJsonObjectUnsupported(ClientResultException exception)
    {
        var message = exception.Message ?? string.Empty;
        return message.Contains("response_format", StringComparison.OrdinalIgnoreCase)
            || message.Contains("json_object", StringComparison.OrdinalIgnoreCase);
    }

    public static bool LooksLikeToolsUnsupported(ClientResultException exception)
    {
        var message = exception.Message ?? string.Empty;
        if (ContainsAny(message, DirectToolsUnsupportedPhrases))
        {
            return true;
        }

        return message.Contains("tools", StringComparison.OrdinalIgnoreCase)
            && ContainsAny(message, ToolsUnsupportedQualifiers);
    }

    private static bool ContainsAny(string message, string[] phrases) =>
        Array.Exists(phrases, phrase => message.Contains(phrase, StringComparison.OrdinalIgnoreCase));
}
