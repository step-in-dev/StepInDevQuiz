using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed record CrosswordPackageDocument(
    string Format,
    int Version,
    DateTimeOffset ExportedAt,
    IReadOnlyList<string> Folders,
    IReadOnlyList<CrosswordPackageEntry> Crosswords)
{
    public string? PackageVersion { get; init; }

    public string? PackageTitle { get; init; }
}

public sealed record CrosswordPackageEntry(
    string? FolderName,
    string Title,
    int Rows,
    int Columns,
    IReadOnlyList<CrosswordPlacement> Placements,
    IReadOnlyList<string>? EntryOrder = null);

public sealed record CrosswordPackageImportResult(
    IReadOnlyList<Guid> CrosswordIds,
    IReadOnlyList<string> FolderNames,
    int OverwrittenCount = 0);

public sealed record CrosswordPackageImportSelection(
    IReadOnlyList<int> CrosswordIndexes,
    IReadOnlyList<string> FolderNames,
    IReadOnlyList<PackageImportItemChoice>? ItemChoices = null);
