using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public interface IBuiltInTypingTexts
{
    IReadOnlyList<BuiltInTypingText> All { get; }

    IReadOnlyList<BuiltInTypingText> ByLanguage(TypingLanguage language);

    bool TryGetById(string id, out BuiltInTypingText text);

    bool TryGetByCode(string code, out BuiltInTypingText text);

    bool IsCodeTaken(string code);
}
