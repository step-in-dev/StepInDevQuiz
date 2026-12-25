using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingTakingService : ITypingTakingService
{
    private readonly ITypingTextRepository _repository;
    private readonly IBuiltInTypingTexts _builtIn;

    public TypingTakingService(
        ITypingTextRepository repository,
        IBuiltInTypingTexts builtIn)
    {
        _repository = repository;
        _builtIn = builtIn;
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
        var config = await _repository.GetCatalogConfig(cancellationToken);
        if (config is null || !string.Equals(config.Code, normalized, StringComparison.Ordinal))
        {
            throw TypingTextNotFoundException.ForCode(normalized);
        }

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
            var customItems = (await _repository.ListAllCustom(cancellationToken))
                .Where(text => IsLanguageEnabled(config, text.Language) && TypingReadiness.Check(text).IsReady)
                .OrderBy(text => TypingText.DisplayTitle(text.Title), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(text => text.Id);
            foreach (var text in customItems)
            {
                items.Add(ToCustomItem(text));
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
            TypingTextNormalizer.NormalizeSpaces(text.Body),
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
            TypingTextNormalizer.NormalizeSpaces(text.Body).Length,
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
