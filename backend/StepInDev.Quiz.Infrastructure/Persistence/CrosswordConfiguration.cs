using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class CrosswordFolderConfiguration : IEntityTypeConfiguration<CrosswordFolder>
{
    public void Configure(EntityTypeBuilder<CrosswordFolder> builder)
    {
        builder.ToTable("CrosswordFolders");
        builder.HasKey(folder => folder.Id);
        builder.Property(folder => folder.Name).IsRequired();
        builder.Property(folder => folder.CreatedAt).IsRequired();
        builder.Property(folder => folder.UpdatedAt).IsRequired();
        builder.HasIndex(folder => folder.Name).IsUnique();
    }
}

public sealed class CrosswordConfiguration : IEntityTypeConfiguration<Crossword>
{
    public void Configure(EntityTypeBuilder<Crossword> builder)
    {
        builder.ToTable("Crosswords");
        builder.HasKey(crossword => crossword.Id);
        builder.Property(crossword => crossword.Code).IsRequired();
        builder.Property(crossword => crossword.Title).IsRequired();
        builder.Property(crossword => crossword.FolderId);
        builder.Property(crossword => crossword.CreatedAt).IsRequired();
        builder.Property(crossword => crossword.UpdatedAt).IsRequired();
        builder.HasIndex(crossword => crossword.Code).IsUnique();
        builder.HasIndex(crossword => crossword.FolderId);

        builder.HasOne<CrosswordFolder>()
            .WithMany()
            .HasForeignKey(crossword => crossword.FolderId)
            .OnDelete(DeleteBehavior.SetNull);

        var converter = new ValueConverter<CrosswordLayout, string>(
            layout => SerializeLayout(layout),
            json => DeserializeLayout(json));

        var comparer = new ValueComparer<CrosswordLayout>(
            (left, right) => LayoutsEqual(left, right),
            layout => LayoutHash(layout),
            layout => CloneLayout(layout));

        builder.Property(crossword => crossword.Layout)
            .HasColumnName("LayoutJson")
            .HasConversion(converter)
            .Metadata.SetValueComparer(comparer);

        builder.Property(crossword => crossword.Layout).IsRequired();
    }

    private static string SerializeLayout(CrosswordLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

        var storage = new CrosswordLayoutStorage(layout.Rows, layout.Columns, layout.Placements);
        return JsonSerializer.Serialize(storage, CrosswordLayoutJsonContext.Default.CrosswordLayoutStorage);
    }

    private static CrosswordLayout DeserializeLayout(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidCrosswordException("Сетка кроссворда пуста.");
        }

        CrosswordLayoutStorage storage;
        try
        {
            storage = JsonSerializer.Deserialize(json, CrosswordLayoutJsonContext.Default.CrosswordLayoutStorage)
                ?? throw new InvalidCrosswordException("Не удалось прочитать сетку кроссворда.");
        }
        catch (InvalidCrosswordException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw new InvalidCrosswordException("Не удалось прочитать сетку кроссворда.", ex);
        }

        return CrosswordLayout.FromPlacements(
            storage.Rows,
            storage.Columns,
            storage.Placements ?? []);
    }

    private static bool LayoutsEqual(CrosswordLayout? left, CrosswordLayout? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        if (left.Rows != right.Rows || left.Columns != right.Columns)
        {
            return false;
        }

        var leftPlacements = left.Placements;
        var rightPlacements = right.Placements;
        if (leftPlacements.Count != rightPlacements.Count)
        {
            return false;
        }

        for (var index = 0; index < leftPlacements.Count; index++)
        {
            if (leftPlacements[index] != rightPlacements[index])
            {
                return false;
            }
        }

        return true;
    }

    private static int LayoutHash(CrosswordLayout layout)
    {
        var hash = new HashCode();
        hash.Add(layout.Rows);
        hash.Add(layout.Columns);
        foreach (var placement in layout.Placements)
        {
            hash.Add(placement);
        }

        return hash.ToHashCode();
    }

    private static CrosswordLayout CloneLayout(CrosswordLayout layout) =>
        CrosswordLayout.FromPlacements(layout.Rows, layout.Columns, layout.Placements.ToArray());
}
