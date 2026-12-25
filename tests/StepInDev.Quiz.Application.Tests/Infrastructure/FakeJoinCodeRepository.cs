using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Abstractions;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeJoinCodeRepository : IJoinCodeRepository
{
    private readonly IQuizRepository _quizzes;
    private readonly ICrosswordRepository _crosswords;
    private readonly ITypingTextRepository _typingTexts;

    public FakeJoinCodeRepository(
        IQuizRepository quizzes,
        ICrosswordRepository crosswords,
        ITypingTextRepository typingTexts)
    {
        _quizzes = quizzes;
        _crosswords = crosswords;
        _typingTexts = typingTexts;
    }

    public async Task<JoinCodeTarget> ResolveUserCode(
        string code,
        CancellationToken cancellationToken = default)
    {
        if (await _quizzes.IsCodeTaken(code, cancellationToken))
        {
            return JoinCodeTarget.Quiz;
        }

        if (await _crosswords.IsCodeTaken(code, cancellationToken))
        {
            return JoinCodeTarget.Crossword;
        }

        if (await _typingTexts.GetByCode(code, cancellationToken) is not null)
        {
            return JoinCodeTarget.TypingText;
        }

        var catalog = await _typingTexts.GetCatalogConfig(cancellationToken);
        if (catalog is not null && string.Equals(catalog.Code, code, StringComparison.Ordinal))
        {
            return JoinCodeTarget.TypingCatalog;
        }

        return JoinCodeTarget.None;
    }

    public async Task<bool> IsCodeTaken(string code, CancellationToken cancellationToken = default) =>
        await ResolveUserCode(code, cancellationToken) != JoinCodeTarget.None;
}
