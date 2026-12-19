namespace StepInDev.Quiz.Application.Llm;

public static class LlmGenerationStatuses
{
    public const string PlanningQuiz = "Составляем план теста…";
    public const string WritingQuestions = "Модель составляет вопросы…";
    public const string WritingCrosswordWords = "Модель составляет слова и описания…";
    public const string WritingCrosswordClues = "Модель составляет описания…";
    public const string StudyingTask = "Модель изучает задание…";
    public const string StudyingFindings = "Модель изучает найденное…";
    public const string Repairing = "Просим модель исправить ответ…";
    public const string CheckingQuestions = "Проверяем вопросы и ответы…";

    public static bool KeepsLastToolCallVisible(string statusDetail) =>
        statusDetail is StudyingTask or StudyingFindings;
}
