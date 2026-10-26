using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class QuizFolderConfiguration : IEntityTypeConfiguration<QuizFolder>
{
    public void Configure(EntityTypeBuilder<QuizFolder> builder)
    {
        builder.ToTable("QuizFolders");
        builder.HasKey(folder => folder.Id);
        builder.Property(folder => folder.Name).IsRequired();
        builder.Property(folder => folder.CreatedAt).IsRequired();
        builder.Property(folder => folder.UpdatedAt).IsRequired();
        builder.HasIndex(folder => folder.Name).IsUnique();
    }
}

public sealed class QuizConfiguration : IEntityTypeConfiguration<Domain.Quizzes.Quiz>
{
    public void Configure(EntityTypeBuilder<Domain.Quizzes.Quiz> builder)
    {
        builder.ToTable("Quizzes");
        builder.HasKey(quiz => quiz.Id);
        builder.Property(quiz => quiz.Code).IsRequired();
        builder.Property(quiz => quiz.Title).IsRequired();
        builder.Property(quiz => quiz.FolderId);
        builder.Property(quiz => quiz.CreatedAt).IsRequired();
        builder.Property(quiz => quiz.UpdatedAt).IsRequired();
        builder.Property(quiz => quiz.OverrideTakingSettings).IsRequired();
        builder.Property(quiz => quiz.CollectStudentInfo).IsRequired();
        builder.Property(quiz => quiz.TimeLimitMinutes);
        builder.HasIndex(quiz => quiz.Code).IsUnique();
        builder.HasIndex(quiz => quiz.FolderId);

        builder.HasOne<QuizFolder>()
            .WithMany()
            .HasForeignKey(quiz => quiz.FolderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(quiz => quiz.Questions)
            .WithOne()
            .HasForeignKey("QuizId")
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.Navigation(quiz => quiz.Questions)
            .HasField("_questions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("Questions");
        builder.HasKey(question => question.Id);
        builder.Property(question => question.Prompt).IsRequired();
        builder.Property(question => question.Type).HasConversion<string>().IsRequired();
        builder.Property(question => question.AcceptedAnswer).IsRequired();
        builder.Property(question => question.Points).IsRequired().HasDefaultValue(QuizLimits.DefaultQuestionPoints);
        builder.Property(question => question.ImageId).HasMaxLength(QuizImage.IdLength);
        builder.Property(question => question.Order).IsRequired();
        builder.HasIndex("QuizId", nameof(Question.Order));
        builder.HasIndex(question => question.ImageId);

        builder.HasOne<QuizImage>()
            .WithMany()
            .HasForeignKey(question => question.ImageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(question => question.Choices)
            .WithOne()
            .HasForeignKey("QuestionId")
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.Navigation(question => question.Choices)
            .HasField("_choices")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class QuizImageConfiguration : IEntityTypeConfiguration<QuizImage>
{
    public void Configure(EntityTypeBuilder<QuizImage> builder)
    {
        builder.ToTable("QuizImages");
        builder.HasKey(image => image.Id);
        builder.Property(image => image.Id).HasMaxLength(QuizImage.IdLength);
        builder.Property(image => image.ContentType).IsRequired().HasMaxLength(64);
        builder.Property(image => image.Width).IsRequired();
        builder.Property(image => image.Height).IsRequired();
        builder.Property(image => image.Data).IsRequired();
        builder.Property(image => image.CreatedAt).IsRequired();
    }
}

public sealed class ChoiceConfiguration : IEntityTypeConfiguration<Choice>
{
    public void Configure(EntityTypeBuilder<Choice> builder)
    {
        builder.ToTable("Choices");
        builder.HasKey(choice => choice.Id);
        builder.Property(choice => choice.Text).IsRequired();
        builder.Property(choice => choice.Match).IsRequired();
        builder.Property(choice => choice.IsCorrect).IsRequired();
        builder.Property(choice => choice.Order).IsRequired();
        builder.HasIndex("QuestionId", nameof(Choice.Order));
    }
}
