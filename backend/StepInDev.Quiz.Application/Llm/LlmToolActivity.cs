using System.Text.Json;

namespace StepInDev.Quiz.Application.Llm;

public sealed record LlmToolActivity(string Name, string Detail)
{
    public string DisplayText =>
        string.IsNullOrWhiteSpace(Detail)
            ? $"Using {Name}"
            : $"Using {Name} {Detail}";

    public static LlmToolActivity FromCall(string name, string argumentsJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new LlmToolActivity(name, SummarizeArguments(name, argumentsJson));
    }

    public static string SummarizeArguments(string name, string argumentsJson)
    {
        if (!TryParseObject(argumentsJson, out var args))
        {
            return string.Empty;
        }

        var field = name switch
        {
            "grep" => "pattern",
            _ => "path"
        };

        return ReadString(args, field);
    }

    private static bool TryParseObject(string argumentsJson, out JsonElement args)
    {
        if (string.IsNullOrWhiteSpace(argumentsJson))
        {
            args = default;
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            args = document.RootElement.Clone();
            return args.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            args = default;
            return false;
        }
    }

    private static string ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return string.Empty;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()?.Trim() ?? string.Empty,
            JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
            _ => value.ToString()
        };
    }
}
