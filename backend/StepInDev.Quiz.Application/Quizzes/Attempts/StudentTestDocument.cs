using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record StudentTestDocument(
    string Id,
    string Title,
    IReadOnlyList<StudentQuestion> Questions,
    int? TimeLimitMinutes = null,
    bool ForwardOnly = false,
    bool Practice = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    QuestionShuffle? QuestionShuffle = null);

public sealed record StudentQuestion(
    string Id,
    string Prompt,
    string Type,
    IReadOnlyList<StudentChoice> Choices,
    IReadOnlyList<string> Terms,
    StudentImage? Image = null,
    int Points = QuizLimits.DefaultQuestionPoints,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? OpenTextInput = null);

public sealed record StudentChoice(string Id, string Text);

public sealed record StudentImage(string Src, int Width, int Height);

public sealed record QuizSubmission(
    IReadOnlyList<SubmittedAnswer> Answers,
    Guid? AttemptId = null,
    string? FullName = null,
    int? FocusLossCount = null,
    int? CurrentQuestion = null);

public sealed record SubmittedAnswer(Guid QuestionId, IReadOnlyList<Guid>? ChoiceIds, string? Text);

public sealed record QuizGrade(int Correct, int Total, IReadOnlyList<QuestionGrade> Questions);

public sealed record QuestionGrade(
    Guid QuestionId,
    bool IsCorrect,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? EarnedPoints = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? TotalPoints = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? IsManualOverride = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? AutoEarnedPoints = null);
