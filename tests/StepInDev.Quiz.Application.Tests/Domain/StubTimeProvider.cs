namespace StepInDev.Quiz.Application.Tests.Domain;

internal sealed class StubTimeProvider : TimeProvider
{
    public StubTimeProvider(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; set; }

    public override DateTimeOffset GetUtcNow() => UtcNow;
}
