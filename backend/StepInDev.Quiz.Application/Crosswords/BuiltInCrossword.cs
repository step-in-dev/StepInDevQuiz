using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed record BuiltInCrossword(
    string Id,
    string Code,
    int Grade,
    string Title,
    string Source,
    CrosswordLayout Layout);
