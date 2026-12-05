namespace StepInDev.Quiz.Domain.Quizzes;

public static class QuizLimits
{
    public const int MaxQuestionsPerQuiz = 200;

    public const int MaxChoicesPerQuestion = 32;

    public const int MaxMatchingPairs = 6;

    public const int MinMatchingPairs = 3;

    public const int MinOrderSteps = 3;

    public const int MinQuestionPoints = 1;

    public const int MaxQuestionPoints = 5;

    public const int DefaultQuestionPoints = 1;

    public const int MaxAdditionalAcceptedAnswers = 16;

    public static int NormalizeQuestionPoints(int points) =>
        points is >= MinQuestionPoints and <= MaxQuestionPoints
            ? points
            : DefaultQuestionPoints;

    public const int MinTimeLimitMinutes = 1;

    public const int MaxTimeLimitMinutes = 60;

    public const int DefaultTimeLimitMinutes = 10;

    /// <summary>Max stored image size after desktop normalization (and for package import).</summary>
    public const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>Max width or height for a stored / imported image (pixels).</summary>
    public const int MaxImageEdgePixels = 4096;

    /// <summary>Max total uncompressed image bytes loaded from one .sidquiz package.</summary>
    public const int MaxPackageImageBytes = 32 * 1024 * 1024;
}
