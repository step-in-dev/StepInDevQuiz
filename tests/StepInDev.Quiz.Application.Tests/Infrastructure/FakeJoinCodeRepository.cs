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
        if (await _quizzes.IsCodeTaken(code, exceptQuizId: null, cancellationToken))
        {
            return JoinCodeTarget.Quiz;
        }

        if (await _crosswords.IsCodeTaken(code, exceptCrosswordId: null, cancellationToken))
        {
            return JoinCodeTarget.Crossword;
        }

        if (await _typingTexts.IsCodeTaken(code, exceptTypingTextId: null, cancellationToken))
        {
            return JoinCodeTarget.TypingText;
        }

        if (await _typingTexts.IsCatalogCodeTaken(code, cancellationToken))
        {
            return JoinCodeTarget.TypingCatalog;
        }

        return JoinCodeTarget.None;
    }

    public async Task<bool> IsCodeTaken(string code, CancellationToken cancellationToken = default) =>
        await ResolveUserCode(code, cancellationToken) != JoinCodeTarget.None;
}
