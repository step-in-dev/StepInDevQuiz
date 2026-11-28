using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class LlmRequestLogRegistrationTests
{
    [Test]
    public void AddQuizCoreServices_UsesFileLogInDebugAndNullLogInRelease()
    {
        using var factory = new StudentHostFactory();
        var log = factory.Services.GetRequiredService<ILlmRequestLog>();

#if DEBUG
        Assert.That(log.FilePath, Does.EndWith("llm-requests.log"));
#else
        Assert.That(log.FilePath, Is.Empty);
#endif
    }
}
