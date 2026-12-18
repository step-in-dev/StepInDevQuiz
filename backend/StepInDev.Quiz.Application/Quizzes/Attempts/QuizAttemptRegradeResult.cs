using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizAttemptRegradeResult(int Correct, int Total, int OtherMatchingWrongCount);

public sealed record AcceptOpenTextKeyResult(
    bool AddedToQuiz,
    OpenTextRule? OpenTextRule,
    int RegradedAttemptsCount);
