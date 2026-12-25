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
    DateTimeOffset UpdatedAt);

public sealed record TypingTextDetails(
    Guid Id,
    string Title,
    TypingLanguage Language,
    string Body,
    string Code,
    Guid? FolderId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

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
    bool IsBuiltIn);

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
    string Code,
    IReadOnlyList<string> EnabledLanguages,
    IReadOnlyList<StudentTypingCatalogSection> Sections);
