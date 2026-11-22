using System.ClientModel;
using System.ClientModel.Primitives;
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
        ILlmToolSession? tools = null,
        IProgress<LlmToolActivity>? progress = null,
        string? writingStatus = null,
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
        if (_transport is not null)
        {
            clientOptions.Transport = _transport;
        }

        clientOptions.AddPolicy(
            new RequestHeaderPolicy(Guid.NewGuid().ToString("N")),
            PipelinePosition.PerCall);

        var client = new ChatClient(
            configured.Model,
            new ApiKeyCredential(configured.ApiKey),
            clientOptions);

        var call = new CallState(
            progress,
            string.IsNullOrWhiteSpace(writingStatus)
                ? LlmGenerationStatuses.WritingQuestions
                : writingStatus);
        _requestLog.BeginSession(
            configured.Model,
            configured.BaseUrl,
            tools?.Tools.Select(tool => tool.Name).ToArray() ?? []);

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
            throw Wrap(ex);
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
        try
        {
            return ExtractRequiredText(
                await CompleteTurnAsync(
                    client,
                    messages,
                    includeProviderExtras: true,
                    jsonObject: true,
                    tools: null,
                    call,
                    cancellationToken));
        }
        catch (ClientResultException ex) when (ex.Status == (int)HttpStatusCode.BadRequest && ShouldRetryWithoutProviderExtras(ex))
        {
            try
            {
                return ExtractRequiredText(
                    await CompleteTurnAsync(
                        client,
                        messages,
                        includeProviderExtras: false,
                        jsonObject: false,
                        tools: null,
                        call,
                        cancellationToken));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception retryEx)
            {
                throw Wrap(retryEx);
            }
        }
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
                messages.Add(new AssistantChatMessage(completion));
                foreach (var toolCall in completion.ToolCalls)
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

                    if (string.IsNullOrWhiteSpace(result))
                    {
                        result = "(empty)";
                    }

                    messages.Add(new ToolChatMessage(toolCall.Id, result));
                }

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
        try
        {
            return await CompleteTurnAsync(
                client,
                messages,
                includeProviderExtras: true,
                jsonObject,
                tools,
                call,
                cancellationToken);
        }
        catch (ClientResultException ex) when (ex.Status == (int)HttpStatusCode.BadRequest)
        {
            if (ShouldRetryWithoutProviderExtras(ex))
            {
                try
                {
                    return await CompleteTurnAsync(
                        client,
                        messages,
                        includeProviderExtras: false,
                        jsonObject: false,
                        tools,
                        call,
                        cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (ClientResultException retryEx) when (retryEx.Status == (int)HttpStatusCode.BadRequest && tools is not null && LooksLikeToolsUnsupported(retryEx))
                {
                    throw ToolsUnsupported(retryEx);
                }
                catch (Exception retryEx)
                {
                    throw Wrap(retryEx);
                }
            }

            if (tools is not null && LooksLikeToolsUnsupported(ex))
            {
                throw ToolsUnsupported(ex);
            }

            throw Wrap(ex);
        }
    }

    private static void ReportStatus(CallState call, string text) =>
        call.Progress?.Report(LlmToolActivity.Status(text));

    private async Task<ChatCompletion> CompleteTurnAsync(
        ChatClient client,
        IReadOnlyList<ChatMessage> messages,
        bool includeProviderExtras,
        bool jsonObject,
        ILlmToolSession? tools,
        CallState call,
        CancellationToken cancellationToken)
    {
        call.Turn++;
        var logMessages = messages.Select(ToLogMessage).ToArray();
        _requestLog.RecordTurn(
            call.Turn,
            jsonObject,
            tools is not null,
            logMessages);

        var options = CreateOptions(includeProviderExtras, jsonObject, tools);
        var completion = (await client.CompleteChatAsync(messages, options, cancellationToken)).Value;
        if (completion.FinishReason == ChatFinishReason.Length)
        {
            throw new QuizGenerationException("Ответ модели оборвался до полного JSON.");
        }

        _requestLog.RecordTurn(
            call.Turn,
            jsonObject,
            tools is not null,
            logMessages,
            ToResponseBody(completion));

        return completion;
    }

    private static ChatCompletionOptions CreateOptions(
        bool includeProviderExtras,
        bool jsonObject,
        ILlmToolSession? tools)
    {
        var options = new ChatCompletionOptions
        {
            MaxOutputTokenCount = 16384,
            Temperature = 0.2f
        };

        if (tools is not null)
        {
            foreach (var tool in tools.Tools)
            {
                options.Tools.Add(ChatTool.CreateFunctionTool(
                    tool.Name,
                    tool.Description,
                    BinaryData.FromString(tool.ParametersJsonSchema)));
            }
        }

        if (includeProviderExtras && jsonObject)
        {
            options.ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat();
        }

        return options;
    }

    private static string ExtractRequiredText(ChatCompletion completion)
    {
        var text = ExtractText(completion);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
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

    private static string ToResponseBody(ChatCompletion completion)
    {
        var body = ExtractText(completion);
        if (completion.ToolCalls is not { Count: > 0 })
        {
            return body;
        }

        var calls = string.Join(
            Environment.NewLine,
            completion.ToolCalls.Select(call =>
                $"tool_call {call.FunctionName} {call.FunctionArguments}"));
        return string.IsNullOrWhiteSpace(body)
            ? calls
            : body + Environment.NewLine + calls;
    }

    private static bool HasToolCalls(ChatCompletion completion)
    {
        return completion.FinishReason == ChatFinishReason.ToolCalls
            || (completion.ToolCalls is { Count: > 0 });
    }

    private static bool LooksLikeJsonObject(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLineEnd = trimmed.IndexOf('\n');
            if (firstLineEnd < 0)
            {
                return false;
            }

            trimmed = trimmed[(firstLineEnd + 1)..];
            var fence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0)
            {
                trimmed = trimmed[..fence];
            }

            trimmed = trimmed.Trim();
        }

        return trimmed.StartsWith('{');
    }

    private static QuizGenerationException ToolsUnsupported(Exception exception)
    {
        return new QuizGenerationException(
            "Этот провайдер не поддерживает инструменты. Выберите модель с вызовом функций или генерируйте без папки с материалами.",
            exception);
    }

    private static QuizGenerationException Wrap(Exception exception)
    {
        if (exception is QuizGenerationException generation)
        {
            return generation;
        }

        if (exception is ClientResultException client)
        {
            var detail = string.IsNullOrWhiteSpace(client.Message)
                ? "Провайдер отклонил запрос."
                : client.Message;
            return new QuizGenerationException(detail, client);
        }

        if (exception is TimeoutException or TaskCanceledException)
        {
            return new QuizGenerationException("Провайдер не ответил вовремя.", exception);
        }

        return new QuizGenerationException("Запрос к провайдеру не выполнен.", exception);
    }

    private static bool ShouldRetryWithoutProviderExtras(ClientResultException exception)
    {
        var message = exception.Message ?? string.Empty;
        return message.Contains("response_format", StringComparison.OrdinalIgnoreCase)
            || message.Contains("json_object", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeToolsUnsupported(ClientResultException exception)
    {
        var message = exception.Message ?? string.Empty;
        return message.Contains("tool_choice", StringComparison.OrdinalIgnoreCase)
            || message.Contains("tool_calls", StringComparison.OrdinalIgnoreCase)
            || message.Contains("function calling", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unknown parameter: tools", StringComparison.OrdinalIgnoreCase)
            || message.Contains("'tools'", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("tools", StringComparison.OrdinalIgnoreCase)
                && (message.Contains("unsupported", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("not support", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("unrecognized", StringComparison.OrdinalIgnoreCase)));
    }

    private sealed class CallState(IProgress<LlmToolActivity>? progress, string writingStatus)
    {
        public int Turn;
        public IProgress<LlmToolActivity>? Progress { get; } = progress;
        public string WritingStatus { get; } = writingStatus;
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
