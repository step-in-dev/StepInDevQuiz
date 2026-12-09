using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Desktop.Hosting;

public static class DesktopComposition
{
    public static async Task<ServiceProvider> BuildServiceProviderAsync()
    {
        var services = new ServiceCollection();
        services.AddDesktopQuizCoreServices();
        var provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
        QuizDatabase.Migrate(db);
        await scope.ServiceProvider.GetRequiredService<IQuizImageService>()
            .PurgeUnreferenced()
            .ConfigureAwait(false);

        return provider;
    }
}
