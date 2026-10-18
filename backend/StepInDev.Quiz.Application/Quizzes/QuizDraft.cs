using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizSummary(Guid Id, string Title, DateTimeOffset UpdatedAt);

public sealed record QuizLibraryEntry(Guid Id, string Title, DateTimeOffset UpdatedAt, Guid? FolderId);

public sealed record QuizFolderSummary(Guid Id, string Name, DateTimeOffset UpdatedAt);

public sealed record QuizDraft(
    Guid Id,
    string Title,
    string Code,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<QuestionDraft> Questions,
    bool OverrideTakingSettings = false,
    bool CollectStudentInfo = true,
    int? TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes);

public sealed record QuestionDraft(
    Guid Id,
    string Prompt,
    QuestionType Type,
    string AcceptedAnswer,
    IReadOnlyList<ChoiceDraft> Choices,
    int Points = QuizLimits.DefaultQuestionPoints);

public sealed record ChoiceDraft(
    Guid Id,
    string Text,
    bool IsCorrect,
    string Match = "");
