using System.Text;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

public sealed class FileLlmRequestLog : ILlmRequestLog
{
    private readonly object _gate = new();
    private readonly string _path;

    public FileLlmRequestLog(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public string FilePath => _path;

    public void BeginSession(string model, string baseUrl, IReadOnlyList<string> toolNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        ArgumentNullException.ThrowIfNull(toolNames);

        var tools = toolNames.Count == 0
            ? "(none)"
            : string.Join(", ", toolNames);

        var text = $"""
            LLM request log
            The API key is not written to this file.

            Started: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}
            Model: {model}
            URL: {baseUrl}
            Tools: {tools}

            """;

        lock (_gate)
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_path, text);
        }
    }

    public void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var builder = new StringBuilder();
        builder.AppendLine();
        builder.Append("======== Turn ").Append(turn).AppendLine(" ========");
        builder.AppendLine(jsonObject ? "json_object: yes" : "json_object: no");
        builder.AppendLine(toolsEnabled ? "tools: yes" : "tools: no");

        foreach (var message in messages)
        {
            builder.AppendLine();
            builder.Append("--- ").Append(message.Role).AppendLine(" ---");
            builder.AppendLine(message.Body);
        }

        lock (_gate)
        {
            File.AppendAllText(_path, builder.ToString());
        }
    }

    public void RecordToolCall(string name, string argumentsJson, TimeSpan elapsed, int resultChars)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var builder = new StringBuilder();
        builder.AppendLine();
        builder.Append("======== Tool ").Append(name).AppendLine(" ========");
        builder.Append("elapsed_ms: ").Append((long)elapsed.TotalMilliseconds).AppendLine();
        builder.Append("arguments: ").AppendLine(argumentsJson ?? "{}");
        builder.Append("result_chars: ").Append(resultChars).AppendLine();

        lock (_gate)
        {
            File.AppendAllText(_path, builder.ToString());
        }
    }
}
