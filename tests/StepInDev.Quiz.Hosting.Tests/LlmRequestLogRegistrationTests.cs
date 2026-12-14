using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
[NonParallelizable]
public sealed class LlmRequestLogRegistrationTests
{
    [Test]
    public void AddQuizCoreServices_UsesNullLogWhenEnvVarUnset()
    {
        var filePath = ResolveLogFilePath(value: null);

        Assert.That(filePath, Is.Empty);
    }

    [Test]
    public void AddQuizCoreServices_UsesFileLogWhenEnvVarEnabled()
    {
        var filePath = ResolveLogFilePath("1");

        Assert.That(filePath, Does.EndWith("llm-requests.log"));
    }

    [Test]
    public void IsLlmRequestLogEnabled_RecognizesTruthyValues()
    {
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled("1"), Is.True);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled("true"), Is.True);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled("TRUE"), Is.True);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled(" 1 "), Is.True);

        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled(null), Is.False);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled(""), Is.False);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled("0"), Is.False);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled("false"), Is.False);
        Assert.That(QuizServiceCollectionExtensions.IsLlmRequestLogEnabled("yes"), Is.False);
    }

    private static string ResolveLogFilePath(string? value)
    {
        var envVar = QuizServiceCollectionExtensions.LlmRequestLogEnvVar;
        var original = Environment.GetEnvironmentVariable(envVar);
        try
        {
            Environment.SetEnvironmentVariable(envVar, value);
            using var factory = new StudentHostFactory();
            return factory.Services.GetRequiredService<ILlmRequestLog>().FilePath;
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVar, original);
        }
    }
}
