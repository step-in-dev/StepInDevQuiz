using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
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
        builder.Property(quiz => quiz.Mode).HasConversion<string>().IsRequired();
        builder.Property(quiz => quiz.TimeLimitMinutes).IsRequired();
        builder.Property(quiz => quiz.MarkScaleId);
        builder.Property(quiz => quiz.QuestionShuffle).HasConversion<string>().IsRequired();
        builder.HasIndex(quiz => quiz.Code).IsUnique();
        builder.HasIndex(quiz => quiz.FolderId);
        builder.HasIndex(quiz => quiz.MarkScaleId);

        builder.HasOne<QuizFolder>()
            .WithMany()
            .HasForeignKey(quiz => quiz.FolderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<MarkScale>()
            .WithMany()
            .HasForeignKey(quiz => quiz.MarkScaleId)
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

        var converter = new ValueConverter<OpenTextRule?, string?>(
            rule => SerializeOpenTextRule(rule),
            json => DeserializeOpenTextRule(json));
        var comparer = new ValueComparer<OpenTextRule?>(
            (left, right) => OpenTextRule.ValuesEqual(left, right),
            rule => OpenTextRule.ValuesHash(rule),
            rule => OpenTextRule.Copy(rule));
        builder.Property(question => question.OpenTextRule)
            .HasColumnName("OpenTextRuleJson")
            .HasConversion(converter)
            .IsRequired(false)
            .Metadata.SetValueComparer(comparer);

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

    private static string? SerializeOpenTextRule(OpenTextRule? rule)
    {
        var stored = rule?.NormalizeForStorage();
        return stored is null
            ? null
            : JsonSerializer.Serialize(stored, OpenTextRuleJsonContext.Default.OpenTextRule);
    }

    private static OpenTextRule? DeserializeOpenTextRule(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize(json, OpenTextRuleJsonContext.Default.OpenTextRule);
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

public sealed class MarkScaleConfiguration : IEntityTypeConfiguration<MarkScale>
{
    public void Configure(EntityTypeBuilder<MarkScale> builder)
    {
        builder.ToTable("MarkScales");
        builder.HasKey(scale => scale.Id);
        builder.Property(scale => scale.Name).IsRequired().HasMaxLength(MarkScale.NameMaxLength);
        builder.Property(scale => scale.NameNormalized).IsRequired().HasMaxLength(MarkScale.NameMaxLength);
        builder.HasIndex(scale => scale.NameNormalized).IsUnique();
        builder.Property(scale => scale.IsDefaultForNewQuizzes).IsRequired();
        builder.Property(scale => scale.CreatedAt).IsRequired();
        builder.Property(scale => scale.UpdatedAt).IsRequired();

        var converter = new ValueConverter<IReadOnlyList<MarkScaleBand>, string>(
            bands => JsonSerializer.Serialize(bands, MarkScaleBandsJsonContext.Default.IReadOnlyListMarkScaleBand),
            json => DeserializeBands(json));

        var comparer = new ValueComparer<IReadOnlyList<MarkScaleBand>>(
            (left, right) => BandsEqual(left, right),
            bands => BandsHash(bands),
            bands => bands.Select(band => new MarkScaleBand(band.FromPercentInclusive, band.Label)).ToArray());

        builder.Property(scale => scale.Bands)
            .HasColumnName("BandsJson")
            .HasConversion(converter)
            .Metadata.SetValueComparer(comparer);

        builder.Property(scale => scale.Bands).IsRequired();
    }

    private static List<MarkScaleBand> DeserializeBands(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize(json, MarkScaleBandsJsonContext.Default.ListMarkScaleBand) ?? [];
    }

    private static bool BandsEqual(IReadOnlyList<MarkScaleBand>? left, IReadOnlyList<MarkScaleBand>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }

        return true;
    }

    private static int BandsHash(IReadOnlyList<MarkScaleBand> bands)
    {
        var hash = new HashCode();
        foreach (var band in bands)
        {
            hash.Add(band);
        }

        return hash.ToHashCode();
    }
}
