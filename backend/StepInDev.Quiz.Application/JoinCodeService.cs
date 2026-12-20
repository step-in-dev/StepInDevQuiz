using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application;

public sealed class JoinCodeService : IJoinCodeService
{
    private readonly IQuizRepository _quizzes;
    private readonly ICrosswordRepository _crosswords;
    private readonly ITypingTextRepository _typingTexts;
    private readonly IBuiltInTypingTexts _builtInTypingTexts;

    public JoinCodeService(
        IQuizRepository quizzes,
        ICrosswordRepository crosswords,
        ITypingTextRepository typingTexts,
        IBuiltInTypingTexts builtInTypingTexts)
    {
        _quizzes = quizzes;
        _crosswords = crosswords;
        _typingTexts = typingTexts;
        _builtInTypingTexts = builtInTypingTexts;
    }

    public async Task<JoinCodeTarget> Resolve(string code, CancellationToken cancellationToken = default)
    {
        if (await _quizzes.IsCodeTaken(code, exceptQuizId: null, cancellationToken))
        {
            return JoinCodeTarget.Quiz;
        }

        if (await _crosswords.IsCodeTaken(code, exceptCrosswordId: null, cancellationToken))
        {
            return JoinCodeTarget.Crossword;
        }

        if (await _typingTexts.IsCodeTaken(code, exceptTypingTextId: null, cancellationToken)
            || _builtInTypingTexts.IsCodeTaken(code))
        {
            return JoinCodeTarget.TypingText;
        }

        if (await _typingTexts.IsCatalogCodeTaken(code, cancellationToken))
        {
            return JoinCodeTarget.TypingCatalog;
        }

        return JoinCodeTarget.None;
    }

    public async Task<string> GenerateUnique(
        Guid? exceptQuizId = null,
        Guid? exceptCrosswordId = null,
        Guid? exceptTypingTextId = null,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (await IsTaken(code, exceptQuizId, exceptCrosswordId, exceptTypingTextId, cancellationToken))
            {
                continue;
            }

            return code;
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код.");
    }

    private async Task<bool> IsTaken(
        string code,
        Guid? exceptQuizId,
        Guid? exceptCrosswordId,
        Guid? exceptTypingTextId,
        CancellationToken cancellationToken)
    {
        if (await _quizzes.IsCodeTaken(code, exceptQuizId, cancellationToken))
        {
            return true;
        }

        if (await _crosswords.IsCodeTaken(code, exceptCrosswordId, cancellationToken))
        {
            return true;
        }

        if (await _typingTexts.IsCodeTaken(code, exceptTypingTextId, cancellationToken))
        {
            return true;
        }

        if (_builtInTypingTexts.IsCodeTaken(code))
        {
            return true;
        }

        return await _typingTexts.IsCatalogCodeTaken(code, cancellationToken);
    }
}
