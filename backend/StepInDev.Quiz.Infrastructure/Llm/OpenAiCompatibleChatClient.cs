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
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);

    public async Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemPrompt);
        ArgumentException.ThrowIfNullOrWhiteSpace(userPrompt);
        ArgumentNullException.ThrowIfNull(settings);

        var configured = settings.Normalized();
        if (!configured.IsConfigured)
        {
            throw new QuizGenerationException("Set the LLM provider URL, API key, and model in Settings.");
        }

        if (!Uri.TryCreate(configured.BaseUrl, UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new QuizGenerationException("The LLM provider URL is not valid.");
        }

        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = endpoint,
            NetworkTimeout = RequestTimeout,
            UserAgentApplicationId = "StepInDev.Quiz.Desktop"
        };
        clientOptions.AddPolicy(
            new RequestHeaderPolicy(Guid.NewGuid().ToString("N")),
            PipelinePosition.PerCall);

        var client = new ChatClient(
            configured.Model,
            new ApiKeyCredential(configured.ApiKey),
            clientOptions);

        try
        {
            return await CompleteAsync(client, systemPrompt, userPrompt, includeProviderExtras: true, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ClientResultException ex) when (ex.Status == (int)HttpStatusCode.BadRequest && ShouldRetryWithoutProviderExtras(ex))
        {
            try
            {
                return await CompleteAsync(client, systemPrompt, userPrompt, includeProviderExtras: false, cancellationToken);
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
        catch (Exception ex)
        {
            throw Wrap(ex);
        }
    }

    private static async Task<string> CompleteAsync(
        ChatClient client,
        string systemPrompt,
        string userPrompt,
        bool includeProviderExtras,
        CancellationToken cancellationToken)
    {
        var options = CreateOptions(includeProviderExtras);
        var completion = (await client.CompleteChatAsync(
            [
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userPrompt)
            ],
            options,
            cancellationToken)).Value;

        if (completion.FinishReason == ChatFinishReason.Length)
        {
            throw new QuizGenerationException("The model response was cut off before the quiz JSON was complete.");
        }

        var text = string.Concat(completion.Content.Select(part => part.Text));
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new QuizGenerationException("The model returned an empty response.");
        }

        return text;
    }

    private static ChatCompletionOptions CreateOptions(bool includeProviderExtras)
    {
        var options = new ChatCompletionOptions
        {
            MaxOutputTokenCount = 8192,
            Temperature = 0.2f
        };

        if (includeProviderExtras)
        {
            options.ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat();
#pragma warning disable SCME0001
            options.Patch.Set("$.thinking"u8, BinaryData.FromString("""{"type":"disabled"}"""));
#pragma warning restore SCME0001
        }

        return options;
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
                ? "The LLM provider rejected the request."
                : client.Message;
            return new QuizGenerationException(detail, client);
        }

        if (exception is TimeoutException or TaskCanceledException)
        {
            return new QuizGenerationException("The LLM provider timed out.", exception);
        }

        return new QuizGenerationException("The LLM provider request failed.", exception);
    }

    private static bool ShouldRetryWithoutProviderExtras(ClientResultException exception)
    {
        var message = exception.Message ?? string.Empty;
        return message.Contains("response_format", StringComparison.OrdinalIgnoreCase)
            || message.Contains("json_object", StringComparison.OrdinalIgnoreCase)
            || message.Contains("thinking", StringComparison.OrdinalIgnoreCase);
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
