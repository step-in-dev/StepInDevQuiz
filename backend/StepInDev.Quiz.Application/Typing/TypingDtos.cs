using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed record TypingTextLibraryEntry(
    Guid Id,
    string Title,
    TypingLanguage Language,
    string Code,
    Guid? FolderId,
    int CharCount,
    int WordCount,
    bool IsReady,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    TypingMode Mode = TypingMode.Practice,
    bool AllowHints = false,
    DateTimeOffset? LastAttemptAt = null);

public sealed record TypingTextDetails(
    Guid Id,
    string Title,
    TypingLanguage Language,
    string Body,
    string Code,
    Guid? FolderId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    TypingMode Mode = TypingMode.Practice,
    bool AllowHints = false);

public sealed record TypingFolderSummary(Guid Id, string Name, DateTimeOffset UpdatedAt);

public sealed record TypingCatalogSettings(
    string Code,
    bool EnableRu,
    bool EnableEn,
    bool EnableBe,
    bool ShowBuiltIn,
    bool ShowCustom);

public sealed record UpdateTypingCatalogSettingsRequest(
    bool EnableRu,
    bool EnableEn,
    bool EnableBe,
    bool ShowBuiltIn,
    bool ShowCustom);

public sealed record StudentTypingTextDocument(
    string Id,
    string Title,
    string Language,
    string Body,
    bool AllowHints = true);

public sealed record StudentTypingCatalogItem(
    string Id,
    string Title,
    int CharCount);

public sealed record StudentTypingCatalogSection(
    string Key,
    string Title,
    string Language,
    IReadOnlyList<StudentTypingCatalogItem> Items);

public sealed record StudentTypingCatalogDocument(
    IReadOnlyList<string> EnabledLanguages,
    IReadOnlyList<StudentTypingCatalogSection> Sections);
