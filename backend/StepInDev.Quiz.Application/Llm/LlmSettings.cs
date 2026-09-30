namespace StepInDev.Quiz.Application.Llm;

public sealed record LlmSettings(string BaseUrl, string ApiKey, string Model)
{
    public static LlmSettings Empty { get; } = new(string.Empty, string.Empty, string.Empty);

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl)
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(Model);

    public LlmSettings Normalized()
    {
        return new LlmSettings(
            NormalizeBaseUrl(BaseUrl),
            ApiKey?.Trim() ?? string.Empty,
            Model?.Trim() ?? string.Empty);
    }

    public static string NormalizeBaseUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        var normalized = url.Trim();
        while (normalized.EndsWith('/'))
        {
            normalized = normalized[..^1];
        }

        const string completionsSuffix = "/chat/completions";
        if (normalized.EndsWith(completionsSuffix, StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^completionsSuffix.Length];
            while (normalized.EndsWith('/'))
            {
                normalized = normalized[..^1];
            }
        }

        return normalized;
    }
}
