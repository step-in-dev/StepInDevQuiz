using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingTakingService : ITypingTakingService
{
    private readonly ITypingTextRepository _repository;
    private readonly IBuiltInTypingTexts _builtIn;
    private readonly ITypingCatalogService _catalog;

    public TypingTakingService(
        ITypingTextRepository repository,
        IBuiltInTypingTexts builtIn,
        ITypingCatalogService catalog)
    {
        _repository = repository;
        _builtIn = builtIn;
        _catalog = catalog;
    }

    public async Task<StudentTypingTextDocument> GetStudentText(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw TypingTextNotFoundException.ForCode(code);

        var custom = await _repository.GetByCode(normalized, cancellationToken);
        if (custom is not null)
        {
            EnsureReady(custom);
            return ToCustomDocument(custom);
        }

        if (_builtIn.TryGetByCode(normalized, out var builtIn))
        {
            return ToBuiltInDocument(builtIn);
        }

        throw TypingTextNotFoundException.ForCode(normalized);
    }

    public async Task<StudentTypingCatalogDocument> GetStudentCatalog(
        string code,
        CancellationToken cancellationToken = default)
    {
        var config = await RequireCatalog(code, cancellationToken);
        var items = await BuildVisibleItems(config, cancellationToken);
        return new StudentTypingCatalogDocument(
            config.Code,
            EnabledLanguages(config),
            items);
    }

    public async Task<StudentTypingTextDocument> GetStudentCatalogText(
        string catalogCode,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        var config = await RequireCatalog(catalogCode, cancellationToken);
        if (string.IsNullOrWhiteSpace(itemId))
        {
            throw TypingTextNotFoundException.ForCode(catalogCode);
        }

        if (_builtIn.TryGetById(itemId, out var builtIn)
            && config.ShowBuiltIn
            && IsLanguageEnabled(config, builtIn.Language))
        {
            return ToBuiltInDocument(builtIn);
        }

        if (Guid.TryParse(itemId, out var customId) && config.ShowCustom)
        {
            var custom = await _repository.GetById(customId, cancellationToken);
            if (custom is not null
                && IsLanguageEnabled(config, custom.Language)
                && TypingReadiness.Check(custom).IsReady)
            {
                return ToCustomDocument(custom);
            }
        }

        throw new TypingTextNotFoundException($"Текст «{itemId}» не найден.");
    }

    private async Task<TypingCatalogConfig> RequireCatalog(string code, CancellationToken cancellationToken)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw TypingTextNotFoundException.ForCode(code);
        var settings = await _catalog.GetSettings(cancellationToken);
        if (!string.Equals(settings.Code, normalized, StringComparison.Ordinal))
        {
            throw TypingTextNotFoundException.ForCode(normalized);
        }

        var config = await _repository.GetCatalogConfig(cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
        return config;
    }

    private async Task<IReadOnlyList<StudentTypingCatalogItem>> BuildVisibleItems(
        TypingCatalogConfig config,
        CancellationToken cancellationToken)
    {
        var items = new List<StudentTypingCatalogItem>();
        if (config.ShowBuiltIn)
        {
            items.AddRange(_builtIn.All.Where(text => IsLanguageEnabled(config, text.Language)).Select(ToBuiltInItem));
        }

        if (config.ShowCustom)
        {
            foreach (var text in await _repository.ListAllCustom(cancellationToken))
            {
                if (IsLanguageEnabled(config, text.Language) && TypingReadiness.Check(text).IsReady)
                {
                    items.Add(ToCustomItem(text));
                }
            }
        }

        return items;
    }

    private static void EnsureReady(TypingText text)
    {
        var readiness = TypingReadiness.Check(text);
        if (!readiness.IsReady)
        {
            throw new TypingTextNotReadyException(
                "Текст ещё не готов к прохождению.",
                readiness.Issues);
        }
    }

    private static StudentTypingTextDocument ToCustomDocument(TypingText text) =>
        new(
            text.Id.ToString(),
            TypingText.DisplayTitle(text.Title),
            TypingCopy.LanguageCode(text.Language),
            Category: null,
            text.Body,
            IsBuiltIn: false);

    private static StudentTypingTextDocument ToBuiltInDocument(BuiltInTypingText text) =>
        new(
            text.Id,
            text.Title,
            TypingCopy.LanguageCode(text.Language),
            TypingCopy.CategoryCode(text.Category),
            text.Body,
            IsBuiltIn: true);

    private static StudentTypingCatalogItem ToBuiltInItem(BuiltInTypingText text) =>
        new(
            text.Id,
            text.Title,
            TypingCopy.LanguageCode(text.Language),
            TypingCopy.CategoryCode(text.Category),
            text.Body.Length,
            IsBuiltIn: true);

    private static StudentTypingCatalogItem ToCustomItem(TypingText text) =>
        new(
            text.Id.ToString(),
            TypingText.DisplayTitle(text.Title),
            TypingCopy.LanguageCode(text.Language),
            Category: null,
            text.Body.Length,
            IsBuiltIn: false);

    private static List<string> EnabledLanguages(TypingCatalogConfig config)
    {
        var languages = new List<string>(3);
        if (config.EnableRu)
        {
            languages.Add("ru");
        }

        if (config.EnableEn)
        {
            languages.Add("en");
        }

        if (config.EnableBe)
        {
            languages.Add("be");
        }

        return languages;
    }

    private static bool IsLanguageEnabled(TypingCatalogConfig config, TypingLanguage language) =>
        language switch
        {
            TypingLanguage.Ru => config.EnableRu,
            TypingLanguage.En => config.EnableEn,
            TypingLanguage.Be => config.EnableBe,
            _ => false
        };
}
