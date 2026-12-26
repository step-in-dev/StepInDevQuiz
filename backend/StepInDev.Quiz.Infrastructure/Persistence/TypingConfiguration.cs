using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class TypingFolderConfiguration : IEntityTypeConfiguration<TypingFolder>
{
    public void Configure(EntityTypeBuilder<TypingFolder> builder)
    {
        builder.ToTable("TypingFolders");
        builder.HasKey(folder => folder.Id);
        builder.Property(folder => folder.Name).IsRequired();
        builder.Property(folder => folder.CreatedAt).IsRequired();
        builder.Property(folder => folder.UpdatedAt).IsRequired();
        builder.HasIndex(folder => folder.Name).IsUnique();
    }
}

public sealed class TypingTextConfiguration : IEntityTypeConfiguration<TypingText>
{
    public void Configure(EntityTypeBuilder<TypingText> builder)
    {
        builder.ToTable("TypingTexts");
        builder.HasKey(text => text.Id);
        builder.Property(text => text.Code).IsRequired();
        builder.Property(text => text.Title).IsRequired();
        builder.Property(text => text.Language).HasConversion<int>().IsRequired();
        builder.Property(text => text.Body).IsRequired();
        builder.Property(text => text.FolderId);
        builder.Property(text => text.Mode).HasConversion<int>().HasDefaultValue(TypingMode.Practice).IsRequired();
        builder.Property(text => text.AllowHints).HasDefaultValue(false).IsRequired();
        builder.Property(text => text.CreatedAt).IsRequired();
        builder.Property(text => text.UpdatedAt).IsRequired();
        builder.HasIndex(text => text.Code).IsUnique();
        builder.HasIndex(text => text.FolderId);

        builder.HasOne<TypingFolder>()
            .WithMany()
            .HasForeignKey(text => text.FolderId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class TypingCatalogConfigConfiguration : IEntityTypeConfiguration<TypingCatalogConfig>
{
    public void Configure(EntityTypeBuilder<TypingCatalogConfig> builder)
    {
        builder.ToTable("TypingCatalogConfigs");
        builder.HasKey(config => config.Id);
        builder.Property(config => config.Id).ValueGeneratedNever();
        builder.Property(config => config.Code).IsRequired();
        builder.Property(config => config.EnableRu).IsRequired();
        builder.Property(config => config.EnableEn).IsRequired();
        builder.Property(config => config.EnableBe).IsRequired();
        builder.Property(config => config.ShowBuiltIn).IsRequired();
        builder.Property(config => config.ShowCustom).IsRequired();
        builder.Property(config => config.UpdatedAt).IsRequired();
        builder.HasIndex(config => config.Code).IsUnique();
    }
}
