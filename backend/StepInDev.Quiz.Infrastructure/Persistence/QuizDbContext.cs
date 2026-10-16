using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public class QuizDbContext : DbContext
{
    public QuizDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<Domain.Quizzes.Quiz> Quizzes => Set<Domain.Quizzes.Quiz>();

    public DbSet<QuizFolder> QuizFolders => Set<QuizFolder>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<Choice> Choices => Set<Choice>();

    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuizDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
