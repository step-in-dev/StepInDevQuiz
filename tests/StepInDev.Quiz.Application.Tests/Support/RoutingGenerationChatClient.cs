using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Support;

internal sealed class RoutingGenerationChatClient : ILlmChatClient
{
    private readonly object _gate = new();

    public int CallCount { get; private set; }

    public List<string> SystemPrompts { get; } = [];

    public List<string> UserPrompts { get; } = [];

    public List<ILlmToolSession?> ToolsPerCall { get; } = [];

    public List<IProgress<LlmToolActivity>?> ProgressPerCall { get; } = [];

    public List<LlmReasoningEffort> ReasoningEffortsPerCall { get; } = [];

    public List<string?> SessionLabelsPerCall { get; } = [];

    public string? FailSessionLabel { get; init; }

    public string? InvalidChunkSessionLabel { get; init; }

    public int InvalidChunkFailuresRemaining { get; set; } = 1;

    public Func<string, string, LlmChatCallOptions?, string?>? Override { get; init; }

    public async Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        LlmChatCallOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            CallCount++;
            SystemPrompts.Add(systemPrompt);
            UserPrompts.Add(userPrompt);
            ToolsPerCall.Add(options?.Tools);
            ProgressPerCall.Add(options?.Progress);
            ReasoningEffortsPerCall.Add(options?.ReasoningEffort ?? LlmReasoningEffort.None);
            SessionLabelsPerCall.Add(options?.SessionLabel);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (options?.Tools is not null && ReadFileOnTools)
        {
            await options.Tools.ExecuteAsync("read_file", ReadFileArguments, cancellationToken);
        }

        if (FailSessionLabel is not null
            && string.Equals(options?.SessionLabel, FailSessionLabel, StringComparison.Ordinal))
        {
            throw new QuizGenerationException("shard failed");
        }

        if (Override?.Invoke(systemPrompt, userPrompt, options) is { } custom)
        {
            return custom;
        }

        if (InvalidChunkSessionLabel is not null
            && string.Equals(options?.SessionLabel, InvalidChunkSessionLabel, StringComparison.Ordinal)
            && InvalidChunkFailuresRemaining > 0)
        {
            InvalidChunkFailuresRemaining--;
            return """{"questions":[]}""";
        }

        return Respond(systemPrompt, userPrompt, options);
    }

    public bool ReadFileOnTools { get; init; }

    public string ReadFileArguments { get; init; } = """{"path":"notes.md"}""";

    private static string Respond(string systemPrompt, string userPrompt, LlmChatCallOptions? options)
    {
        var label = options?.SessionLabel ?? string.Empty;
        if (label == "Blueprint" || userPrompt.Contains("assign a distinct focus", StringComparison.Ordinal))
        {
            return BlueprintJson(userPrompt);
        }

        if (label == "Variant research" || userPrompt.Contains("Do not rewrite the questions yet", StringComparison.Ordinal))
        {
            return """{"title":"Variant title","materialFiles":["notes.md"]}""";
        }

        if (userPrompt.Contains("Questions to audit:", StringComparison.Ordinal)
            || label.StartsWith("Audit", StringComparison.Ordinal))
        {
            return AuditJson(userPrompt, label);
        }

        if (userPrompt.Contains("rewrite ONLY source question numbers", StringComparison.Ordinal)
            || label.StartsWith("Variant ", StringComparison.Ordinal))
        {
            return VariantChunkJson(userPrompt, includeTitle: userPrompt.Contains("Include a non-empty", StringComparison.Ordinal));
        }

        if (userPrompt.Contains("Assignment: write ONLY questions", StringComparison.Ordinal)
            || label.StartsWith("Draft ", StringComparison.Ordinal))
        {
            return DraftChunkJson(userPrompt);
        }

        if (systemPrompt.Contains("additional school quiz", StringComparison.OrdinalIgnoreCase))
        {
            return AdditionalJson(CountFromPrompt(userPrompt, "Number of questions:"));
        }

        if (systemPrompt.Contains("parallel variant", StringComparison.OrdinalIgnoreCase))
        {
            return VariantChunkJson(
                "Assignment: rewrite ONLY source question numbers 1 to "
                + CountFromPrompt(userPrompt, "Number of questions to rewrite:")
                + " ("
                + CountFromPrompt(userPrompt, "Number of questions to rewrite:")
                + " questions)",
                includeTitle: true);
        }

        return DraftQuizJson(CountFromPrompt(userPrompt, "Number of questions:"));
    }

    private static string BlueprintJson(string userPrompt)
    {
        var count = CountFromPrompt(userPrompt, "Number of questions:");
        var slots = new StringBuilder();
        for (var number = 1; number <= count; number++)
        {
            if (number > 1)
            {
                slots.Append(',');
            }

            slots.Append(CultureInfo.InvariantCulture, $"{{\"number\":{number},\"focus\":\"focus {number}\"}}");
        }

        return $"{{\"title\":\"Planned quiz\",\"materialFiles\":[\"notes.md\"],\"slots\":[{slots}]}}";
    }

    private static string DraftChunkJson(string userPrompt)
    {
        var match = Regex.Match(userPrompt, @"write ONLY questions (\d+) to (\d+)");
        var start = match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
        var end = match.Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : start;
        return QuestionsJson(start, end, includeTitle: false);
    }

    private static string VariantChunkJson(string userPrompt, bool includeTitle)
    {
        var match = Regex.Match(userPrompt, @"rewrite ONLY source question numbers (\d+) to (\d+)");
        var start = match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
        var end = match.Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : start;
        return QuestionsJson(start, end, includeTitle, variant: true);
    }

    private static string DraftQuizJson(int count) => QuestionsJson(1, Math.Max(1, count), includeTitle: true);

    private static string AdditionalJson(int count) => QuestionsJson(1, Math.Max(1, count), includeTitle: false);

    private static string QuestionsJson(int start, int end, bool includeTitle, bool variant = false)
    {
        var builder = new StringBuilder();
        builder.Append('{');
        if (includeTitle)
        {
            builder.Append("\"title\":\"Generated quiz\",");
        }

        builder.Append("\"questions\":[");
        for (var number = start; number <= end; number++)
        {
            if (number > start)
            {
                builder.Append(',');
            }

            var prompt = variant
                ? $"Variant question {number}?"
                : $"Question {number}?";
            builder.Append(CultureInfo.InvariantCulture, $"{{\"prompt\":\"{prompt}\",\"type\":\"open-text\",\"acceptedAnswer\":\"{number}\",\"points\":2}}");
        }

        builder.Append("]}");
        return builder.ToString();
    }

    private static string AuditJson(string userPrompt, string label)
    {
        var numbers = new List<int>();
        if (label.StartsWith("Audit ", StringComparison.Ordinal))
        {
            var match = Regex.Match(userPrompt, @"question numbers \[([0-9, ]+)\]");
            if (match.Success)
            {
                foreach (var part in match.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    numbers.Add(int.Parse(part, CultureInfo.InvariantCulture));
                }
            }
        }

        if (numbers.Count == 0)
        {
            foreach (Match match in Regex.Matches(userPrompt, "\"number\":(\\d+)"))
            {
                numbers.Add(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
            }
        }

        if (numbers.Count == 0)
        {
            numbers.Add(1);
        }

        var items = string.Join(",", numbers.Distinct().Select(number => $"{{\"number\":{number},\"ok\":true,\"tier\":\"apply\"}}"));
        return $"{{\"results\":[{items}]}}";
    }

    private static int CountFromPrompt(string userPrompt, string marker)
    {
        var index = userPrompt.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return 1;
        }

        var rest = userPrompt[(index + marker.Length)..].TrimStart();
        var digits = new string(rest.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, CultureInfo.InvariantCulture, out var count) ? count : 1;
    }
}
