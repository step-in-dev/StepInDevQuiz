using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Net;
using OpenAI;
using OpenAI.Chat;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Llm;

public sealed class OpenAiCompatibleChatClient : ILlmChatClient
{
    private const string UserAgent = "StepInDev.Quiz.Desktop/1.0";
    private const int MaxToolRounds = 35;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);
    private static readonly HttpClient SharedHttpClient = new(
        new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10) })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };
    private static readonly HttpClientPipelineTransport SharedTransport = new(SharedHttpClient);

    private readonly ILlmRequestLog _requestLog;
    private readonly PipelineTransport? _transport;

    public OpenAiCompatibleChatClient()
        : this(NullLlmRequestLog.Instance)
    {
    }

    public OpenAiCompatibleChatClient(ILlmRequestLog requestLog)
        : this(requestLog, transport: null)
    {
    }

    internal OpenAiCompatibleChatClient(ILlmRequestLog requestLog, PipelineTransport? transport)
    {
        _requestLog = requestLog ?? NullLlmRequestLog.Instance;
        _transport = transport;
    }

    public async Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        LlmChatCallOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemPrompt);
        ArgumentException.ThrowIfNullOrWhiteSpace(userPrompt);
        ArgumentNullException.ThrowIfNull(settings);

        var configured = settings.Normalized();
        if (!configured.IsConfigured)
        {
            throw new QuizGenerationException("Укажите адрес провайдера, ключ API и модель в настройках.");
        }

        if (!Uri.TryCreate(configured.BaseUrl, UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new QuizGenerationException("Адрес провайдера некорректен.");
        }

        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = endpoint,
            NetworkTimeout = RequestTimeout,
            UserAgentApplicationId = "StepInDev.Quiz.Desktop"
        };
        clientOptions.Transport = _transport ?? SharedTransport;

        clientOptions.AddPolicy(
            new RequestHeaderPolicy(Guid.NewGuid().ToString("N")),
            PipelinePosition.PerCall);

        var client = new ChatClient(
            configured.Model,
            new ApiKeyCredential(configured.ApiKey),
            clientOptions);

        var tools = options?.Tools;
        var progress = options?.Progress;
        var writingStatus = options?.WritingStatus;
        var reasoningEffort = options?.ReasoningEffort ?? LlmReasoningEffort.None;
        using var logSession = _requestLog.StartSession(
            configured.Model,
            configured.BaseUrl,
            tools?.Tools.Select(tool => tool.Name).ToArray() ?? [],
            options?.SessionLabel);
        var call = new CallState(
            progress,
            string.IsNullOrWhiteSpace(writingStatus)
                ? LlmGenerationStatuses.WritingQuestions
                : writingStatus,
            reasoningEffort,
            logSession);

        try
        {
            if (tools is null)
            {
                return await CompleteWithoutToolsAsync(client, systemPrompt, userPrompt, call, cancellationToken);
            }

            return await CompleteWithToolsAsync(client, systemPrompt, userPrompt, tools, call, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (QuizGenerationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw OpenAiErrorClassifier.Wrap(ex);
        }
    }

    private async Task<string> CompleteWithoutToolsAsync(
        ChatClient client,
        string systemPrompt,
        string userPrompt,
        CallState call,
        CancellationToken cancellationToken)
    {
        ChatMessage[] messages =
        [
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userPrompt)
        ];

        ReportStatus(call, call.WritingStatus);
        return ExtractRequiredText(
            await CompleteTurnWithRetryAsync(
                client,
                messages,
                jsonObject: true,
                tools: null,
                call,
                cancellationToken));
    }

    private async Task<string> CompleteWithToolsAsync(
        ChatClient client,
        string systemPrompt,
        string userPrompt,
        ILlmToolSession tools,
        CallState call,
        CancellationToken cancellationToken)
    {
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userPrompt)
        };

        for (var round = 0; round < MaxToolRounds; round++)
        {
            ReportStatus(
                call,
                round == 0 ? LlmGenerationStatuses.StudyingTask : LlmGenerationStatuses.StudyingFindings);
            var completion = await CompleteTurnWithRetryAsync(
                client,
                messages,
                jsonObject: false,
                tools,
                call,
                cancellationToken);

            if (HasToolCalls(completion))
            {
                await AppendToolCallResultsAsync(messages, completion, tools, cancellationToken);
                continue;
            }

            var text = ExtractText(completion);
            if (!string.IsNullOrWhiteSpace(text) && LooksLikeJsonObject(text))
            {
                return text;
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                messages.Add(new AssistantChatMessage(completion));
            }

            messages.Add(new UserChatMessage("Return a json object only. Do not call tools."));
            ReportStatus(call, call.WritingStatus);
            return ExtractRequiredText(
                await CompleteTurnWithRetryAsync(
                    client,
                    messages,
                    jsonObject: true,
                    tools: null,
                    call,
                    cancellationToken));
        }

        throw new QuizGenerationException("Модель сделала слишком много вызовов инструментов и не вернула ответ.");
    }

    private async Task<ChatCompletion> CompleteTurnWithRetryAsync(
        ChatClient client,
        IReadOnlyList<ChatMessage> messages,
        bool jsonObject,
        ILlmToolSession? tools,
        CallState call,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var sendJsonObject = jsonObject && call.IncludeJsonObject;
            try
            {
                return await CompleteTurnAsync(
                    client,
                    messages,
                    call.IncludeReasoningEffort,
                    sendJsonObject,
                    tools,
                    call,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (ClientResultException ex) when (ex.Status == (int)HttpStatusCode.BadRequest)
            {
                if (TryDisableRejectedExtras(ex, sendJsonObject, call))
                {
                    continue;
                }

                if (tools is not null && OpenAiErrorClassifier.LooksLikeToolsUnsupported(ex))
                {
                    throw OpenAiErrorClassifier.ToolsUnsupported(ex);
                }

                throw OpenAiErrorClassifier.Wrap(ex);
            }
        }
    }

    private static bool TryDisableRejectedExtras(
        ClientResultException ex,
        bool sentJsonObject,
        CallState call)
    {
        var disabled = false;
        if (call.IncludeReasoningEffort && OpenAiErrorClassifier.LooksLikeReasoningEffortUnsupported(ex))
        {
            call.IncludeReasoningEffort = false;
            disabled = true;
        }

        if (sentJsonObject && OpenAiErrorClassifier.LooksLikeJsonObjectUnsupported(ex))
        {
            call.IncludeJsonObject = false;
            disabled = true;
        }

        return disabled;
    }

    private static async Task AppendToolCallResultsAsync(
        List<ChatMessage> messages,
        ChatCompletion completion,
        ILlmToolSession tools,
        CancellationToken cancellationToken)
    {
        messages.Add(new AssistantChatMessage(completion));
        foreach (var toolCall in completion.ToolCalls)
        {
            var result = await ExecuteSingleToolCallAsync(toolCall, tools, cancellationToken);
            messages.Add(new ToolChatMessage(toolCall.Id, result));
        }
    }

    private static async Task<string> ExecuteSingleToolCallAsync(
        ChatToolCall toolCall,
        ILlmToolSession tools,
        CancellationToken cancellationToken)
    {
        var arguments = toolCall.FunctionArguments?.ToString() ?? "{}";
        string result;
        try
        {
            result = await tools.ExecuteAsync(toolCall.FunctionName, arguments, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result = $"Tool error: {ex.Message}";
        }

        return string.IsNullOrWhiteSpace(result) ? "(empty)" : result;
    }

    private static void ReportStatus(CallState call, string text) =>
        call.Progress?.Report(LlmToolActivity.Status(text));

    private async Task<ChatCompletion> CompleteTurnAsync(
        ChatClient client,
        IReadOnlyList<ChatMessage> messages,
        bool includeReasoningEffort,
        bool jsonObject,
        ILlmToolSession? tools,
        CallState call,
        CancellationToken cancellationToken)
    {
        call.Turn++;
        var loggingEnabled = _requestLog is not NullLlmRequestLog;
        LlmRequestLogMessage[]? logMessages = null;
        var loggedEffort = includeReasoningEffort ? call.ReasoningEffort : (LlmReasoningEffort?)null;
        if (loggingEnabled)
        {
            logMessages = messages.Select(ToLogMessage).ToArray();
            call.LogSession.RecordTurn(
                call.Turn,
                jsonObject,
                tools is not null,
                logMessages,
                reasoningEffort: loggedEffort);
        }

        var options = OpenAiChatOptionsFactory.Create(
            includeReasoningEffort,
            jsonObject,
            tools,
            call.ReasoningEffort);
        var startedAt = Stopwatch.GetTimestamp();
        var result = await client.CompleteChatAsync(messages, options, cancellationToken);
        var elapsed = Stopwatch.GetElapsedTime(startedAt);
        var completion = result.Value;
        if (loggingEnabled)
        {
            var diagnostics = LlmUsageExtractor.ExtractDiagnostics(result, elapsed);
            call.LogSession.RecordTurn(
                call.Turn,
                jsonObject,
                tools is not null,
                logMessages!,
                ToResponseBody(completion, diagnostics.ReasoningContent),
                diagnostics.Usage,
                loggedEffort);
        }

        if (completion.FinishReason == ChatFinishReason.Length)
        {
            throw new QuizGenerationException("Ответ модели оборвался до полного JSON.");
        }

        return completion;
    }

    private static string ExtractRequiredText(ChatCompletion completion)
    {
        var text = ExtractText(completion);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw QuizGenerationException.EmptyResponse();
        }

        return text;
    }

    private static string ExtractText(ChatCompletion completion)
    {
        return string.Concat(completion.Content.Select(part => part.Text));
    }

    private static LlmRequestLogMessage ToLogMessage(ChatMessage message)
    {
        var role = message switch
        {
            SystemChatMessage => "system",
            UserChatMessage => "user",
            AssistantChatMessage => "assistant",
            ToolChatMessage => "tool",
            _ => message.GetType().Name
        };

        var body = message.Content is { Count: > 0 }
            ? string.Concat(message.Content.Select(part => part.Text))
            : string.Empty;

        if (message is AssistantChatMessage assistant && assistant.ToolCalls is { Count: > 0 })
        {
            var calls = string.Join(
                Environment.NewLine,
                assistant.ToolCalls.Select(call =>
                    $"tool_call {call.FunctionName} {call.FunctionArguments}"));
            body = string.IsNullOrWhiteSpace(body)
                ? calls
                : body + Environment.NewLine + calls;
        }

        if (message is ToolChatMessage tool && !string.IsNullOrWhiteSpace(tool.ToolCallId))
        {
            body = string.IsNullOrWhiteSpace(body)
                ? $"tool_call_id {tool.ToolCallId}"
                : $"tool_call_id {tool.ToolCallId}{Environment.NewLine}{body}";
        }

        return new LlmRequestLogMessage(role, body);
    }

    private static string ToResponseBody(ChatCompletion completion, string? reasoningContent)
    {
        var body = ExtractText(completion);
        if (completion.ToolCalls is { Count: > 0 })
        {
            var calls = string.Join(
                Environment.NewLine,
                completion.ToolCalls.Select(call =>
                    $"tool_call {call.FunctionName} {call.FunctionArguments}"));
            return string.IsNullOrWhiteSpace(body)
                ? calls
                : body + Environment.NewLine + calls;
        }

        return string.IsNullOrWhiteSpace(body)
            ? LlmUsageExtractor.FormatEmptyResponseBody(body, reasoningContent)
            : body;
    }

    private static bool HasToolCalls(ChatCompletion completion)
    {
        return completion.FinishReason == ChatFinishReason.ToolCalls
            || (completion.ToolCalls is { Count: > 0 });
    }

    private static bool LooksLikeJsonObject(string text) =>
        LlmGenerationHelper.StripMarkdownFence(text).StartsWith('{');

    private sealed class CallState(
        IProgress<LlmToolActivity>? progress,
        string writingStatus,
        LlmReasoningEffort reasoningEffort,
        ILlmRequestLogSession logSession)
    {
        public int Turn;
        public bool IncludeReasoningEffort { get; set; } = true;
        public bool IncludeJsonObject { get; set; } = true;
        public IProgress<LlmToolActivity>? Progress { get; } = progress;
        public string WritingStatus { get; } = writingStatus;
        public LlmReasoningEffort ReasoningEffort { get; } = reasoningEffort;
        public ILlmRequestLogSession LogSession { get; } = logSession;
    }

    private sealed class RequestHeaderPolicy : PipelinePolicy
    {
        private readonly string _sessionId;

        public RequestHeaderPolicy(string sessionId)
        {
            _sessionId = sessionId;
        }

        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            ApplyHeaders(message);
            ProcessNext(message, pipeline, currentIndex);
        }

        public override async ValueTask ProcessAsync(
            PipelineMessage message,
            IReadOnlyList<PipelinePolicy> pipeline,
            int currentIndex)
        {
            ApplyHeaders(message);
            await ProcessNextAsync(message, pipeline, currentIndex);
        }

        private void ApplyHeaders(PipelineMessage message)
        {
            message.Request.Headers.Set("User-Agent", UserAgent);
            message.Request.Headers.Set("x-opencode-session", _sessionId);
        }
    }
}
