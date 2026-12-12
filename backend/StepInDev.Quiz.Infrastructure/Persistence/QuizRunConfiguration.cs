using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class QuizRunConfiguration : IEntityTypeConfiguration<QuizRun>
{
    public void Configure(EntityTypeBuilder<QuizRun> builder)
    {
        builder.ToTable("QuizRuns");
        builder.HasKey(run => run.Id);
        builder.Property(run => run.QuizId).IsRequired();
        builder.Property(run => run.Name)
            .IsRequired()
            .HasDefaultValue(string.Empty)
            .HasMaxLength(QuizRun.NameMaxLength);
        builder.Property(run => run.CreatedAt).IsRequired();
        builder.Property(run => run.IsActive).IsRequired();
        builder.HasIndex(run => new { run.QuizId, run.CreatedAt })
            .HasDatabaseName("IX_QuizRuns_QuizId_CreatedAt");
        builder.HasIndex(run => run.QuizId)
            .IsUnique()
            .HasFilter("\"IsActive\" = 1")
            .HasDatabaseName("IX_QuizRuns_QuizId_Active");

        builder.HasOne<Domain.Quizzes.Quiz>()
            .WithMany()
            .HasForeignKey(run => run.QuizId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
    }
}
