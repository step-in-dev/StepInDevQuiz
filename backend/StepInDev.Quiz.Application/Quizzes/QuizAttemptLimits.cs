using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static class QuizAttemptLimits
{
    public const int FullNameMaxLength = 200;

    public const int AnswerTextMaxLength = 200;

    /// <summary>IPv6 textual form is at most 45 characters.</summary>
    public const int ClientIpAddressMaxLength = 45;

    public const int MaxQuestionsPerQuiz = QuizLimits.MaxQuestionsPerQuiz;

    public const int MaxChoicesPerQuestion = QuizLimits.MaxChoicesPerQuestion;

    public const int MaxMatchingPairs = QuizLimits.MaxMatchingPairs;

    public const int MaxFocusLossCount = QuizAttempt.MaxFocusLossCount;
}
