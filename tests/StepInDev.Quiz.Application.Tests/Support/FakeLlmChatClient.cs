using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Support;

internal sealed class FakeLlmChatClient : ILlmChatClient
{
    private readonly object _gate = new();
    private readonly Queue<string> _responses;

    public FakeLlmChatClient(params string[] responses)
    {
        Assert.That(responses, Is.Not.Empty);
        _responses = new Queue<string>(responses);
    }

    public bool ExecuteListFiles { get; init; }

    public bool RepeatLastResponse { get; init; }

    public int CallCount { get; private set; }

    public string LastSystemPrompt { get; private set; } = string.Empty;

    public string LastUserPrompt { get; private set; } = string.Empty;

    public string? LastWritingStatus { get; private set; }

    public ILlmToolSession? LastTools { get; private set; }

    public string LastToolResult { get; private set; } = string.Empty;

    public List<string> SystemPrompts { get; } = [];

    public List<string> UserPrompts { get; } = [];

    public List<ILlmToolSession?> ToolsPerCall { get; } = [];

    public List<IProgress<LlmToolActivity>?> ProgressPerCall { get; } = [];

    public LlmReasoningEffort LastReasoningEffort { get; private set; }

    public List<LlmReasoningEffort> ReasoningEffortsPerCall { get; } = [];

    public List<string?> WritingStatusesPerCall { get; } = [];

    public List<string?> SessionLabelsPerCall { get; } = [];

    public Action<int>? BeforeCall { get; init; }

    public Exception? ExceptionOnCall { get; init; }

    public int[] ExceptionAtCallNumbers { get; init; } = [];

    public async Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        LlmChatCallOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var tools = options?.Tools;
        var progress = options?.Progress;
        var writingStatus = options?.WritingStatus;
        var reasoningEffort = options?.ReasoningEffort ?? LlmReasoningEffort.None;
        int callNumber;
        lock (_gate)
        {
            CallCount++;
            callNumber = CallCount;
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            LastWritingStatus = writingStatus;
            LastTools = tools;
            LastReasoningEffort = reasoningEffort;
            SystemPrompts.Add(systemPrompt);
            UserPrompts.Add(userPrompt);
            ToolsPerCall.Add(tools);
            ProgressPerCall.Add(progress);
            ReasoningEffortsPerCall.Add(reasoningEffort);
            WritingStatusesPerCall.Add(writingStatus);
            SessionLabelsPerCall.Add(options?.SessionLabel);
        }

        Assert.That(systemPrompt, Does.Contain("json"));
        BeforeCall?.Invoke(callNumber);
        if (ExceptionOnCall is not null && ExceptionAtCallNumbers.Contains(callNumber))
        {
            throw ExceptionOnCall;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (ExecuteListFiles && tools is not null)
        {
            var toolResult = await tools.ExecuteAsync("list_files", "{}", cancellationToken);
            lock (_gate)
            {
                LastToolResult = toolResult;
            }
        }

        string content;
        lock (_gate)
        {
            if (_responses.Count == 0)
            {
                Assert.Fail("FakeLlmChatClient has no more responses.");
            }

            content = _responses.Dequeue();
            if (RepeatLastResponse && _responses.Count == 0)
            {
                _responses.Enqueue(content);
            }
        }

        return content;
    }
}
