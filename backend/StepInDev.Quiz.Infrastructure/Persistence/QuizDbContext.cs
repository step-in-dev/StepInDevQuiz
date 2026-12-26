using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;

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
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(TypingText))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(TypingRun))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(TypingAttempt))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(TypingFolder))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(TypingCatalogConfig))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JoinCodeRecord))]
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

    public DbSet<TypingText> TypingTexts => Set<TypingText>();

    public DbSet<TypingRun> TypingRuns => Set<TypingRun>();

    public DbSet<TypingAttempt> TypingAttempts => Set<TypingAttempt>();

    public DbSet<TypingFolder> TypingFolders => Set<TypingFolder>();

    public DbSet<TypingCatalogConfig> TypingCatalogConfigs => Set<TypingCatalogConfig>();

    public DbSet<JoinCodeRecord> JoinCodes => Set<JoinCodeRecord>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        JoinCodeRegistrySync.SaveChanges(this, () => base.SaveChanges(acceptAllChangesOnSuccess));

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default) =>
        JoinCodeRegistrySync.SaveChangesAsync(
            this,
            () => base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken));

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
        modelBuilder.ApplyConfiguration(new TypingFolderConfiguration());
        modelBuilder.ApplyConfiguration(new TypingTextConfiguration());
        modelBuilder.ApplyConfiguration(new TypingRunConfiguration());
        modelBuilder.ApplyConfiguration(new TypingAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new TypingCatalogConfigConfiguration());
        modelBuilder.ApplyConfiguration(new JoinCodeConfiguration());
        base.OnModelCreating(modelBuilder);
    }
}
