using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed record CrosswordGenerationResult(
    CrosswordLayout Layout,
    IReadOnlyList<string> Unplaced);
