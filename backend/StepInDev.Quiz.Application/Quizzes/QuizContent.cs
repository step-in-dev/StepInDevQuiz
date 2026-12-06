using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizSummary(Guid Id, string Title, DateTimeOffset UpdatedAt);

public sealed record QuizLibraryEntry(
    Guid Id,
    string Title,
    DateTimeOffset UpdatedAt,
    Guid? FolderId,
    DateTimeOffset? CreatedAt = null,
    string Code = "",
    QuizMode Mode = QuizMode.Control,
    int QuestionCount = 0,
    int AttemptCount = 0,
    DateTimeOffset? LastAttemptAt = null);

public sealed record QuizFolderSummary(Guid Id, string Name, DateTimeOffset UpdatedAt);

public sealed record QuizContent(
    Guid Id,
    string Title,
    string Code,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<QuestionContent> Questions,
    QuizMode Mode = QuizMode.Control,
    int TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes,
    Guid? MarkScaleId = null,
    QuestionShuffle QuestionShuffle = QuestionShuffle.All);

public sealed record QuestionContent(
    Guid Id,
    string Prompt,
    QuestionType Type,
    string AcceptedAnswer,
    IReadOnlyList<ChoiceContent> Choices,
    int Points = QuizLimits.DefaultQuestionPoints,
    string? ImageId = null,
    OpenTextRule? OpenTextRule = null);

public sealed record ChoiceContent(
    Guid Id,
    string Text,
    bool IsCorrect,
    string Match = "");
