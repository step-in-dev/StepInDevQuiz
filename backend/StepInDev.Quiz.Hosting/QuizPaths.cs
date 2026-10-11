namespace StepInDev.Quiz.Hosting;

public static class QuizPaths
{
    public static string GetQuizDataDirectory()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "StepInDev",
            "Quiz");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public static string GetDesktopSqliteConnectionString() =>
        $"Data Source={Path.Combine(GetQuizDataDirectory(), "quiz.db")}";

    public static string GetSettingsPath() =>
        Path.Combine(GetQuizDataDirectory(), "settings.json");

    public static string GetLlmRequestLogPath() =>
        Path.Combine(GetQuizDataDirectory(), "llm-requests.log");
}
