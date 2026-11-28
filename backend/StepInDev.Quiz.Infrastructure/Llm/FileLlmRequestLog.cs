using System.Text;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

public sealed class FileLlmRequestLog : ILlmRequestLog
{
    private readonly object _gate = new();
    private readonly string _path;
    private string _priorSessions = string.Empty;
    private string _header = string.Empty;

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

        var header = $"""
            LLM request log
            The API key is not written to this file.

            Started: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}
            Model: {model}
            URL: {baseUrl}
            Tools: {tools}

            """;

        lock (_gate)
        {
            if (_header.Length > 0)
            {
                var current = File.Exists(_path)
                    ? File.ReadAllText(_path)
                    : _priorSessions + _header;
                _priorSessions = current.TrimEnd() + "\n\n---\n\n";
            }
            else
            {
                _priorSessions = string.Empty;
            }

            _header = header;
            WriteUnlocked(_priorSessions + header);
        }
    }

    public void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages,
        string? response = null)
    {
        ArgumentNullException.ThrowIfNull(messages);

        lock (_gate)
        {
            var builder = new StringBuilder();
            builder.Append(_priorSessions);
            builder.Append(_header);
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

            if (response is not null)
            {
                builder.AppendLine();
                builder.AppendLine("--- assistant ---");
                builder.AppendLine(response);
            }

            WriteUnlocked(builder.ToString());
        }
    }

    private void WriteUnlocked(string text)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_path, text);
    }
}
