using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application;

public sealed class JoinCodeService : IJoinCodeService
{
    private readonly IJoinCodeRepository _joinCodes;
    private readonly IBuiltInTypingTexts _builtInTypingTexts;

    public JoinCodeService(
        IJoinCodeRepository joinCodes,
        IBuiltInTypingTexts builtInTypingTexts)
    {
        _joinCodes = joinCodes;
        _builtInTypingTexts = builtInTypingTexts;
    }

    public async Task<JoinCodeTarget> Resolve(string code, CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code);
        if (normalized is null)
        {
            return JoinCodeTarget.None;
        }

        if (JoinCode.IsBuiltInCode(normalized))
        {
            return _builtInTypingTexts.IsCodeTaken(normalized)
                ? JoinCodeTarget.TypingText
                : JoinCodeTarget.None;
        }

        return await _joinCodes.ResolveUserCode(normalized, cancellationToken);
    }

    public async Task<string> GenerateUnique(CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (!await _joinCodes.IsCodeTaken(code, cancellationToken))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код.");
    }
}
