using System.Globalization;
using System.Text.Json;

namespace StepInDev.Quiz.Application.Llm;

public sealed record LlmToolActivity(string Name, string Detail)
{
    private const string StatusName = "__status";

    public string DisplayText
    {
        get
        {
            if (Name == StatusName)
            {
                return Detail;
            }

            return string.IsNullOrWhiteSpace(Detail)
                ? $"Вызов {Name}"
                : $"Вызов {Name} {Detail}";
        }
    }

    public static LlmToolActivity Status(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return new LlmToolActivity(StatusName, text.Trim());
    }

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

        return name switch
        {
            "grep" => ReadString(args, "pattern"),
            "read_file" => SummarizeReadFile(args),
            _ => ReadString(args, "path")
        };
    }

    private static string SummarizeReadFile(JsonElement args)
    {
        var path = ReadString(args, "path");
        var offset = ReadOptionalInt(args, "offset");
        var limit = ReadOptionalInt(args, "limit");

        var parts = new List<string>(3);
        if (!string.IsNullOrEmpty(path))
        {
            parts.Add(path);
        }

        if (offset is int offsetValue)
        {
            parts.Add($"смещение {offsetValue}");
        }

        if (limit is int limitValue)
        {
            parts.Add($"{limitValue.ToString(CultureInfo.InvariantCulture)} строк");
        }

        return string.Join(", ", parts);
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

    private static int? ReadOptionalInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(
                value.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed) => parsed,
            _ => null
        };
    }
}
