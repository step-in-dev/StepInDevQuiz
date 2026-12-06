using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed record CrosswordLibraryEntry(
    Guid Id,
    string Title,
    DateTimeOffset UpdatedAt,
    Guid? FolderId,
    DateTimeOffset? CreatedAt = null,
    string Code = "");

public sealed record CrosswordFolderSummary(Guid Id, string Name, DateTimeOffset UpdatedAt);

public sealed record CrosswordDetails(
    Guid Id,
    string Title,
    string Code,
    Guid? FolderId,
    CrosswordLayout Layout,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
