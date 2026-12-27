using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application;

public sealed class JoinCodeService : IJoinCodeService
{
    private readonly IJoinCodeRepository _joinCodes;
    private readonly IBuiltInTypingTexts _builtInTypingTexts;
    private readonly IBuiltInCrosswords _builtInCrosswords;

    public JoinCodeService(
        IJoinCodeRepository joinCodes,
        IBuiltInTypingTexts builtInTypingTexts,
        IBuiltInCrosswords builtInCrosswords)
    {
        ArgumentNullException.ThrowIfNull(joinCodes);
        ArgumentNullException.ThrowIfNull(builtInTypingTexts);
        ArgumentNullException.ThrowIfNull(builtInCrosswords);
        _joinCodes = joinCodes;
        _builtInTypingTexts = builtInTypingTexts;
        _builtInCrosswords = builtInCrosswords;
    }

    public async Task<JoinCodeTarget> Resolve(string code, CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code);
        if (normalized is null)
        {
            return JoinCodeTarget.None;
        }

        if (normalized.Length == JoinCode.BuiltInLength)
        {
            if (_builtInTypingTexts.IsCodeTaken(normalized))
            {
                return JoinCodeTarget.TypingText;
            }

            return _builtInCrosswords.IsCodeTaken(normalized)
                ? JoinCodeTarget.Crossword
                : JoinCodeTarget.None;
        }

        return await _joinCodes.ResolveUserCode(normalized, cancellationToken);
    }

    public Task<string> GenerateUnique(CancellationToken cancellationToken = default) =>
        GenerateUniqueAsync(
            _joinCodes.IsCodeTaken,
            "Не удалось подобрать уникальный код.",
            cancellationToken);

    internal static async Task<string> GenerateUniqueAsync(
        Func<string, CancellationToken, Task<bool>> isCodeTaken,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (!await isCodeTaken(code, cancellationToken))
            {
                return code;
            }
        }

        throw new InvalidOperationException(errorMessage);
    }
}
