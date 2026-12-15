using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed record CrosswordWordsGenerationRequest(
    string Prompt,
    int WordCount,
    IReadOnlyList<MaterialSelection>? Materials = null);

public sealed record CrosswordCluesGenerationRequest(
    IReadOnlyList<string> Words,
    IReadOnlyList<CrosswordEntry> ExistingEntries,
    string? Prompt = null,
    IReadOnlyList<MaterialSelection>? Materials = null);

public sealed record GeneratedCrosswordWords(
    string Title,
    IReadOnlyList<CrosswordEntry> Entries);

public interface ICrosswordLlmService
{
    Task<GeneratedCrosswordWords> GenerateWords(
        CrosswordWordsGenerationRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrosswordEntry>> GenerateClues(
        CrosswordCluesGenerationRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default);
}
