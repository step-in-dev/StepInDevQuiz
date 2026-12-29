using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizPackageDocument(
    string Format,
    int Version,
    DateTimeOffset ExportedAt,
    IReadOnlyList<string> Folders,
    IReadOnlyList<QuizPackageEntry> Quizzes)
{
    public string? PackageVersion { get; init; }

    public string? PackageTitle { get; init; }

    /// <summary>Zip image bytes keyed by package-relative path (e.g. images/abc…png). Filled by Read.</summary>
    [JsonIgnore]
    public IReadOnlyDictionary<string, byte[]> Images { get; init; } =
        new Dictionary<string, byte[]>(StringComparer.Ordinal);
}

public sealed record QuizPackageEntry(
    string? FolderName,
    string Title,
    IReadOnlyList<QuizPackageQuestion> Questions);

public sealed record QuizPackageQuestion(
    string Prompt,
    QuestionType Type,
    string AcceptedAnswer,
    IReadOnlyList<QuizPackageChoice> Choices,
    int Points = QuizLimits.DefaultQuestionPoints,
    string? Image = null,
    OpenTextRule? OpenTextRule = null);

public sealed record QuizPackageChoice(
    string Text,
    bool IsCorrect,
    string Match = "");

public sealed record QuizPackageImportResult(
    IReadOnlyList<Guid> QuizIds,
    IReadOnlyList<string> FolderNames,
    int OverwrittenCount = 0);

public sealed record QuizPackageImportSelection(
    IReadOnlyList<int> QuizIndexes,
    IReadOnlyList<string> FolderNames,
    IReadOnlyList<PackageImportItemChoice>? ItemChoices = null);
