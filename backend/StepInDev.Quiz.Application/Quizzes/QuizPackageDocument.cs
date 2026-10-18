using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizPackageDocument(
    string Format,
    int Version,
    DateTimeOffset ExportedAt,
    IReadOnlyList<string> Folders,
    IReadOnlyList<QuizPackageEntry> Quizzes);

public sealed record QuizPackageEntry(
    string? FolderName,
    string Title,
    IReadOnlyList<QuizPackageQuestion> Questions);

public sealed record QuizPackageQuestion(
    string Prompt,
    QuestionType Type,
    string AcceptedAnswer,
    IReadOnlyList<QuizPackageChoice> Choices,
    int Points = QuizLimits.DefaultQuestionPoints);

public sealed record QuizPackageChoice(
    string Text,
    bool IsCorrect,
    string Match = "");

public sealed record QuizPackageImportResult(
    IReadOnlyList<Guid> QuizIds,
    IReadOnlyList<string> FolderNames);

public sealed record QuizPackageImportSelection(
    IReadOnlyList<int> QuizIndexes,
    IReadOnlyList<string> FolderNames);
