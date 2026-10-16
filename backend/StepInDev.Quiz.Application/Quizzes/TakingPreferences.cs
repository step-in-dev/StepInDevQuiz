namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingPreferences(bool CollectStudentInfo)
{
    public const bool DefaultCollectStudentInfo = false;

    public static TakingPreferences Empty { get; } = new(DefaultCollectStudentInfo);

    public TakingPreferences Normalized() => new(CollectStudentInfo);
}
