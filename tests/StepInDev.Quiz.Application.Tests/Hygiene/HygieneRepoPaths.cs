namespace StepInDev.Quiz.Application.Tests.Hygiene;

internal static class HygieneRepoPaths
{
    public static string FindRepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "StepInDev.Quiz.sln")))
                {
                    return dir.FullName;
                }
            }
        }

        Assert.Fail(
            "Could not find StepInDev.Quiz.sln by walking up from AppContext.BaseDirectory or the current directory.");
        return string.Empty;
    }
}
