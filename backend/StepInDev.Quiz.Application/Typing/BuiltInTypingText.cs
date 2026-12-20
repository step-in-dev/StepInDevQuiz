using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed record BuiltInTypingText(
    string Id,
    string Code,
    string Title,
    TypingLanguage Language,
    TypingCategory Category,
    string Body);
