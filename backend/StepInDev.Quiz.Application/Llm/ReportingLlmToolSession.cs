namespace StepInDev.Quiz.Application.Llm;

internal sealed class ReportingLlmToolSession : ILlmToolSession
{
    private readonly ILlmToolSession _inner;
    private readonly IProgress<LlmToolActivity> _progress;

    public ReportingLlmToolSession(ILlmToolSession inner, IProgress<LlmToolActivity> progress)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(progress);
        _inner = inner;
        _progress = progress;
    }

    public IReadOnlyList<LlmToolDefinition> Tools => _inner.Tools;

    public Task<string> ExecuteAsync(
        string name,
        string argumentsJson,
        CancellationToken cancellationToken)
    {
        _progress.Report(LlmToolActivity.FromCall(name, argumentsJson));
        return _inner.ExecuteAsync(name, argumentsJson, cancellationToken);
    }
}
