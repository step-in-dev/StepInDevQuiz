namespace StepInDev.Quiz.Application.Llm;

public static class LlmGenerationStatuses
{
    public const string WritingQuestions = "Модель составляет вопросы…";
    public const string StudyingTask = "Модель изучает задание…";
    public const string StudyingFindings = "Модель изучает найденное…";
    public const string Repairing = "Просим модель исправить ответ…";

    public static bool KeepsLastToolCallVisible(string statusDetail) =>
        statusDetail is StudyingTask or StudyingFindings;
}
