using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttempt>
{
    public void Configure(EntityTypeBuilder<QuizAttempt> builder)
    {
        builder.ToTable("QuizAttempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.QuizId).IsRequired();
        builder.Property(attempt => attempt.RunId).IsRequired();
        builder.Property(attempt => attempt.FullName).IsRequired();
        builder.Property(attempt => attempt.Status).HasConversion<string>().IsRequired();
        builder.Property(attempt => attempt.OpenedAt).IsRequired();
        builder.Property(attempt => attempt.SubmittedAt);
        builder.Property(attempt => attempt.ProgressUpdatedAt);
        builder.Property(attempt => attempt.Correct);
        builder.Property(attempt => attempt.Total);
        builder.Property(attempt => attempt.FocusLossCount);
        builder.Property(attempt => attempt.CurrentQuestion);
        builder.Property(attempt => attempt.QuestionCount);
        builder.Property(attempt => attempt.ClientIpAddress)
            .HasMaxLength(QuizAttemptLimits.ClientIpAddressMaxLength);
        builder.Property(attempt => attempt.ClientHostName)
            .HasMaxLength(QuizAttemptLimits.ClientHostNameMaxLength);
        builder.Property(attempt => attempt.AnswersJson);
        builder.Property(attempt => attempt.GradeJson);
        builder.Property(attempt => attempt.QuizSnapshotJson);
        builder.HasIndex(attempt => attempt.QuizId);
        builder.HasIndex(attempt => new { attempt.QuizId, attempt.OpenedAt });
        builder.HasIndex(attempt => new { attempt.QuizId, attempt.RunId });
        builder.HasIndex(attempt => attempt.RunId);

        builder.HasOne<QuizRun>()
            .WithMany()
            .HasForeignKey(attempt => attempt.RunId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasOne<Domain.Quizzes.Quiz>()
            .WithMany()
            .HasForeignKey(attempt => attempt.QuizId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
    }
}
