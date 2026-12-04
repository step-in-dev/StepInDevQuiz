using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Support;

internal sealed class FakeLlmChatClient : ILlmChatClient
{
    private readonly Queue<string> _responses;

    public FakeLlmChatClient(params string[] responses)
    {
        Assert.That(responses, Is.Not.Empty);
        _responses = new Queue<string>(responses);
    }

    public bool ExecuteListFiles { get; init; }

    public bool RepeatLastResponse { get; init; } = true;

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

    public Action<int>? BeforeCall { get; init; }

    public Exception? ExceptionOnCall { get; init; }

    public int ExceptionAtCallNumber { get; init; } = -1;

    public async Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        ILlmToolSession? tools = null,
        IProgress<LlmToolActivity>? progress = null,
        string? writingStatus = null,
        CancellationToken cancellationToken = default)
    {
        CallCount++;
        LastSystemPrompt = systemPrompt;
        LastUserPrompt = userPrompt;
        LastWritingStatus = writingStatus;
        LastTools = tools;
        SystemPrompts.Add(systemPrompt);
        UserPrompts.Add(userPrompt);
        ToolsPerCall.Add(tools);
        ProgressPerCall.Add(progress);
        Assert.That(systemPrompt, Does.Contain("json"));
        BeforeCall?.Invoke(CallCount);
        if (ExceptionOnCall is not null && CallCount == ExceptionAtCallNumber)
        {
            throw ExceptionOnCall;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (ExecuteListFiles && tools is not null)
        {
            LastToolResult = await tools.ExecuteAsync("list_files", "{}", cancellationToken);
        }

        if (_responses.Count == 0)
        {
            Assert.Fail("FakeLlmChatClient has no more responses.");
        }

        var content = _responses.Dequeue();
        if (RepeatLastResponse && _responses.Count == 0)
        {
            _responses.Enqueue(content);
        }

        return content;
    }
}
