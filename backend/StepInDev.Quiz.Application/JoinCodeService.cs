using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application;

public sealed class JoinCodeService : IJoinCodeService
{
    private readonly IQuizRepository _quizzes;
    private readonly ICrosswordRepository _crosswords;

    public JoinCodeService(IQuizRepository quizzes, ICrosswordRepository crosswords)
    {
        _quizzes = quizzes;
        _crosswords = crosswords;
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

        return JoinCodeTarget.None;
    }

    public async Task<string> GenerateUnique(
        Guid? exceptQuizId = null,
        Guid? exceptCrosswordId = null,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (await _quizzes.IsCodeTaken(code, exceptQuizId, cancellationToken))
            {
                continue;
            }

            if (await _crosswords.IsCodeTaken(code, exceptCrosswordId, cancellationToken))
            {
                continue;
            }

            return code;
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код.");
    }
}
