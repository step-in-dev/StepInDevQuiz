using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public class QuizDbContext : DbContext
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Domain.Quizzes.Quiz))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Question))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Choice))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(QuizFolder))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(MarkScale))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(QuizImage))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(QuizAttempt))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(QuizRun))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Crossword))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(CrosswordFolder))]
    public QuizDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<Domain.Quizzes.Quiz> Quizzes => Set<Domain.Quizzes.Quiz>();

    public DbSet<QuizFolder> QuizFolders => Set<QuizFolder>();

    public DbSet<MarkScale> MarkScales => Set<MarkScale>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<Choice> Choices => Set<Choice>();

    public DbSet<QuizImage> QuizImages => Set<QuizImage>();

    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();

    public DbSet<QuizRun> QuizRuns => Set<QuizRun>();

    public DbSet<Crossword> Crosswords => Set<Crossword>();

    public DbSet<CrosswordFolder> CrosswordFolders => Set<CrosswordFolder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new QuizFolderConfiguration());
        modelBuilder.ApplyConfiguration(new QuizConfiguration());
        modelBuilder.ApplyConfiguration(new QuestionConfiguration());
        modelBuilder.ApplyConfiguration(new ChoiceConfiguration());
        modelBuilder.ApplyConfiguration(new MarkScaleConfiguration());
        modelBuilder.ApplyConfiguration(new QuizImageConfiguration());
        modelBuilder.ApplyConfiguration(new QuizAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new QuizRunConfiguration());
        modelBuilder.ApplyConfiguration(new CrosswordFolderConfiguration());
        modelBuilder.ApplyConfiguration(new CrosswordConfiguration());
        base.OnModelCreating(modelBuilder);
    }
}
