namespace StepInDev.Quiz.Application.Llm;

public sealed record LlmToolDefinition(
    string Name,
    string Description,
    string ParametersJsonSchema);

public interface ILlmToolSession
{
    IReadOnlyList<LlmToolDefinition> Tools { get; }

    Task<string> ExecuteAsync(
        string name,
        string argumentsJson,
        CancellationToken cancellationToken);
}
