using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class TypingRunConfiguration : IEntityTypeConfiguration<TypingRun>
{
    public void Configure(EntityTypeBuilder<TypingRun> builder)
    {
        builder.ToTable("TypingRuns");
        builder.HasKey(run => run.Id);
        builder.Property(run => run.TypingTextId).IsRequired();
        builder.Property(run => run.Name)
            .IsRequired()
            .HasDefaultValue(string.Empty)
            .HasMaxLength(TypingRun.NameMaxLength);
        builder.Property(run => run.CreatedAt).IsRequired();
        builder.Property(run => run.IsActive).IsRequired();
        builder.HasIndex(run => new { run.TypingTextId, run.CreatedAt })
            .HasDatabaseName("IX_TypingRuns_TypingTextId_CreatedAt");
        builder.HasIndex(run => run.TypingTextId)
            .IsUnique()
            .HasFilter("\"IsActive\" = 1")
            .HasDatabaseName("IX_TypingRuns_TypingTextId_Active");

        builder.HasOne<TypingText>()
            .WithMany()
            .HasForeignKey(run => run.TypingTextId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
    }
}

public sealed class TypingAttemptConfiguration : IEntityTypeConfiguration<TypingAttempt>
{
    public void Configure(EntityTypeBuilder<TypingAttempt> builder)
    {
        builder.ToTable("TypingAttempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.TypingTextId).IsRequired();
        builder.Property(attempt => attempt.RunId).IsRequired();
        builder.Property(attempt => attempt.FullName).IsRequired();
        builder.Property(attempt => attempt.Status).HasConversion<string>().IsRequired();
        builder.Property(attempt => attempt.OpenedAt).IsRequired();
        builder.Property(attempt => attempt.SubmittedAt);
        builder.Property(attempt => attempt.ProgressUpdatedAt);
        builder.Property(attempt => attempt.TypedChars);
        builder.Property(attempt => attempt.TotalChars);
        builder.Property(attempt => attempt.ElapsedMs);
        builder.Property(attempt => attempt.TotalKeystrokes);
        builder.Property(attempt => attempt.CorrectKeystrokes);
        builder.Property(attempt => attempt.ErrorCount);
        builder.Property(attempt => attempt.Cpm);
        builder.Property(attempt => attempt.Accuracy);
        builder.Property(attempt => attempt.WeakChars)
            .HasMaxLength(TypingAttempt.WeakCharsMaxLength);
        builder.Property(attempt => attempt.ClientIpAddress)
            .HasMaxLength(QuizAttemptLimits.ClientIpAddressMaxLength);
        builder.Property(attempt => attempt.ClientHostName)
            .HasMaxLength(QuizAttemptLimits.ClientHostNameMaxLength);
        builder.HasIndex(attempt => attempt.TypingTextId);
        builder.HasIndex(attempt => new { attempt.TypingTextId, attempt.OpenedAt });
        builder.HasIndex(attempt => new { attempt.TypingTextId, attempt.RunId });
        builder.HasIndex(attempt => attempt.RunId);

        builder.HasOne<TypingRun>()
            .WithMany()
            .HasForeignKey(attempt => attempt.RunId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasOne<TypingText>()
            .WithMany()
            .HasForeignKey(attempt => attempt.TypingTextId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
    }
}
