using System.ClientModel;
using System.Text.Json;
using OpenAI.Chat;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

internal static class LlmUsageExtractor
{
    public static LlmTurnUsage? Extract(ClientResult<ChatCompletion> result, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(result);

        var completion = result.Value;
        var sdkUsage = completion.Usage;
        var raw = TryReadRawMetrics(result.GetRawResponse()?.Content);
        if (sdkUsage is null && !raw.HasUsage)
        {
            return null;
        }

        var inputTokens = sdkUsage?.InputTokenCount ?? raw.PromptTokens ?? 0;
        var outputTokens = sdkUsage?.OutputTokenCount ?? raw.CompletionTokens ?? 0;
        var totalTokens = sdkUsage?.TotalTokenCount ?? raw.TotalTokens ?? (inputTokens + outputTokens);
        var cachedTokens = raw.CacheHitTokens
            ?? raw.CachedTokensDetail
            ?? sdkUsage?.InputTokenDetails?.CachedTokenCount;
        var uncachedTokens = raw.CacheMissTokens
            ?? (cachedTokens is { } cached ? Math.Max(0, inputTokens - cached) : null);
        var reasoningTokens = raw.ReasoningTokens
            ?? sdkUsage?.OutputTokenDetails?.ReasoningTokenCount;

        return new LlmTurnUsage
        {
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            TotalTokens = totalTokens,
            CachedInputTokens = cachedTokens,
            UncachedInputTokens = uncachedTokens,
            ReasoningTokens = reasoningTokens,
            ReasoningChars = raw.ReasoningChars,
            FinishReason = FormatFinishReason(completion.FinishReason),
            DurationMs = Math.Max(0L, (long)Math.Round(duration.TotalMilliseconds))
        };
    }

    private static RawMetrics TryReadRawMetrics(BinaryData? content)
    {
        if (content is null)
        {
            return default;
        }

        try
        {
            using var document = JsonDocument.Parse(content.ToMemory());
            return ReadRawMetrics(document.RootElement);
        }
        catch (JsonException)
        {
            return default;
        }
        catch (InvalidOperationException)
        {
            return default;
        }
    }

    private static RawMetrics ReadRawMetrics(JsonElement root)
    {
        var reasoningChars = TryGetReasoningChars(root);
        var usage = ReadUsageObject(root);
        if (usage is null)
        {
            return new RawMetrics { ReasoningChars = reasoningChars };
        }

        var usageElement = usage.Value;
        return new RawMetrics
        {
            HasUsage = true,
            PromptTokens = TryGetInt32(usageElement, "prompt_tokens"),
            CompletionTokens = TryGetInt32(usageElement, "completion_tokens"),
            TotalTokens = TryGetInt32(usageElement, "total_tokens"),
            CacheHitTokens = TryGetInt32(usageElement, "prompt_cache_hit_tokens"),
            CacheMissTokens = TryGetInt32(usageElement, "prompt_cache_miss_tokens"),
            CachedTokensDetail = TryGetNestedInt32(usageElement, "prompt_tokens_details", "cached_tokens"),
            ReasoningTokens = TryGetNestedInt32(usageElement, "completion_tokens_details", "reasoning_tokens"),
            ReasoningChars = reasoningChars
        };
    }

    private static JsonElement? ReadUsageObject(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!root.TryGetProperty("usage", out var usage))
        {
            return null;
        }

        return usage.ValueKind == JsonValueKind.Object ? usage : null;
    }

    private static int? TryGetInt32(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!parent.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var result)
            ? result
            : null;
    }

    private static int? TryGetNestedInt32(JsonElement parent, string name, string nestedName)
    {
        if (parent.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!parent.TryGetProperty(name, out var nested))
        {
            return null;
        }

        return TryGetInt32(nested, nestedName);
    }

    private static int? TryGetReasoningChars(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!root.TryGetProperty("choices", out var choices))
        {
            return null;
        }

        return ReadFirstChoiceReasoningChars(choices);
    }

    private static int? ReadFirstChoiceReasoningChars(JsonElement choices)
    {
        if (choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
        {
            return null;
        }

        var first = choices[0];
        if (first.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!first.TryGetProperty("message", out var message))
        {
            return null;
        }

        return ReadReasoningChars(message);
    }

    private static int? ReadReasoningChars(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!message.TryGetProperty("reasoning_content", out var reasoning))
        {
            return null;
        }

        if (reasoning.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = reasoning.GetString();
        return string.IsNullOrEmpty(text) ? null : text.Length;
    }

    private static string? FormatFinishReason(ChatFinishReason finishReason) =>
        finishReason switch
        {
            ChatFinishReason.Stop => "stop",
            ChatFinishReason.Length => "length",
            ChatFinishReason.ToolCalls => "tool_calls",
            ChatFinishReason.ContentFilter => "content_filter",
            ChatFinishReason.FunctionCall => "function_call",
            _ => null
        };

    private readonly record struct RawMetrics
    {
        public bool HasUsage { get; init; }

        public int? PromptTokens { get; init; }

        public int? CompletionTokens { get; init; }

        public int? TotalTokens { get; init; }

        public int? CacheHitTokens { get; init; }

        public int? CacheMissTokens { get; init; }

        public int? CachedTokensDetail { get; init; }

        public int? ReasoningTokens { get; init; }

        public int? ReasoningChars { get; init; }
    }
}
