namespace StepInDev.Quiz.Application.Quizzes;

public sealed record StudentTestDocument(
    string Id,
    string Title,
    IReadOnlyList<StudentQuestion> Questions,
    int? TimeLimitMinutes = null,
    bool ForwardOnly = false,
    bool Practice = false);

public sealed record StudentQuestion(
    string Id,
    string Prompt,
    string Type,
    IReadOnlyList<StudentChoice> Choices,
    IReadOnlyList<string> Terms,
    StudentImage? Image = null);

public sealed record StudentChoice(string Id, string Text);

public sealed record StudentImage(string Src, int Width, int Height);

public sealed record QuizSubmission(
    IReadOnlyList<SubmittedAnswer> Answers,
    Guid? AttemptId = null,
    string? FullName = null,
    int? FocusLossCount = null);

public sealed record SubmittedAnswer(Guid QuestionId, IReadOnlyList<Guid>? ChoiceIds, string? Text);

public sealed record QuizGrade(int Correct, int Total, IReadOnlyList<QuestionGrade> Questions);

public sealed record QuestionGrade(Guid QuestionId, bool IsCorrect);
