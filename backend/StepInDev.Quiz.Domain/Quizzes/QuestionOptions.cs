namespace StepInDev.Quiz.Domain.Quizzes;

public sealed record QuestionOptions(
    int Points = QuizLimits.DefaultQuestionPoints,
    string? ImageId = null,
    OpenTextRule? OpenTextRule = null);
