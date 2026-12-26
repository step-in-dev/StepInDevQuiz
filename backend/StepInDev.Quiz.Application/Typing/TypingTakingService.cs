using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingTakingService : ITypingTakingService
{
    private readonly ITypingTextRepository _repository;
    private readonly ITypingAttemptRepository _attempts;
    private readonly IBuiltInTypingTexts _builtIn;

    public TypingTakingService(
        ITypingTextRepository repository,
        ITypingAttemptRepository attempts,
        IBuiltInTypingTexts builtIn)
    {
        _repository = repository;
        _attempts = attempts;
        _builtIn = builtIn;
    }

    public async Task<StudentTypingTextDocument> GetStudentText(
        string code,
        Guid? attemptId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw TypingTextNotFoundException.ForCode(code);

        if (normalized.Length == JoinCode.BuiltInLength)
        {
            return _builtIn.TryGetByCode(normalized, out var builtIn)
                ? ToBuiltInDocument(builtIn)
                : throw TypingTextNotFoundException.ForCode(normalized);
        }

        var custom = await _repository.GetByCode(normalized, cancellationToken);
        if (custom is null)
        {
            throw TypingTextNotFoundException.ForCode(normalized);
        }

        EnsureReady(custom);
        if (custom.Mode == TypingMode.Control)
        {
            await EnsureOpenAttempt(custom, attemptId, cancellationToken);
        }

        return ToCustomDocument(custom);
    }

    public async Task<StudentTypingCatalogDocument> GetStudentCatalog(
        string code,
        CancellationToken cancellationToken = default)
    {
        var config = await RequireCatalog(code, cancellationToken);
        var sections = await BuildVisibleSections(config, cancellationToken);
        return new StudentTypingCatalogDocument(
            EnabledLanguages(config),
            sections);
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
                && custom.Mode == TypingMode.Practice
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
        var normalized = JoinCode.TryNormalizeUserCode(code)
            ?? throw TypingTextNotFoundException.ForCode(code);
        var config = await _repository.GetCatalogConfig(cancellationToken);
        if (config is null || !string.Equals(config.Code, normalized, StringComparison.Ordinal))
        {
            throw TypingTextNotFoundException.ForCode(normalized);
        }

        return config;
    }

    private async Task<IReadOnlyList<StudentTypingCatalogSection>> BuildVisibleSections(
        TypingCatalogConfig config,
        CancellationToken cancellationToken)
    {
        var customByLanguage = config.ShowCustom
            ? await LoadCustomByLanguage(config, cancellationToken)
            : new Dictionary<TypingLanguage, List<StudentTypingCatalogItem>>();
        var builtInTexts = config.ShowBuiltIn ? _builtIn.All : [];

        var sections = new List<StudentTypingCatalogSection>();
        foreach (var language in TypingCopy.LanguageOrder)
        {
            if (!IsLanguageEnabled(config, language))
            {
                continue;
            }

            AddLanguageSections(sections, language, customByLanguage, builtInTexts);
        }

        return sections;
    }

    private async Task<Dictionary<TypingLanguage, List<StudentTypingCatalogItem>>> LoadCustomByLanguage(
        TypingCatalogConfig config,
        CancellationToken cancellationToken)
    {
        var allCustom = await _repository.ListAllCustom(cancellationToken);
        return allCustom
            .Where(text =>
                text.Mode == TypingMode.Practice
                && IsLanguageEnabled(config, text.Language)
                && TypingReadiness.Check(text).IsReady)
            .OrderBy(text => TypingText.DisplayTitle(text.Title), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(text => text.Id)
            .GroupBy(text => text.Language)
            .ToDictionary(group => group.Key, group => group.Select(ToCustomItem).ToList());
    }

    private static void AddLanguageSections(
        List<StudentTypingCatalogSection> sections,
        TypingLanguage language,
        Dictionary<TypingLanguage, List<StudentTypingCatalogItem>> customByLanguage,
        IReadOnlyList<BuiltInTypingText> builtInTexts)
    {
        var languageCode = TypingCopy.LanguageCode(language);
        if (customByLanguage.TryGetValue(language, out var customItems) && customItems.Count > 0)
        {
            sections.Add(new StudentTypingCatalogSection(
                TypingCopy.CustomSectionKey,
                TypingCopy.CustomSectionTitle,
                languageCode,
                customItems));
        }

        foreach (var category in TypingCopy.CategoryOrder)
        {
            var categoryItems = builtInTexts
                .Where(text => text.Language == language && text.Category == category)
                .Select(ToBuiltInItem)
                .ToList();
            if (categoryItems.Count == 0)
            {
                continue;
            }

            sections.Add(new StudentTypingCatalogSection(
                TypingCopy.CategoryCode(category),
                TypingCopy.CategoryLabel(category),
                languageCode,
                categoryItems));
        }
    }

    private async Task EnsureOpenAttempt(
        TypingText text,
        Guid? attemptId,
        CancellationToken cancellationToken)
    {
        if (attemptId is not Guid id || id == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        var attempt = await _attempts.GetById(id, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        if (attempt.TypingTextId != text.Id)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тексту.");
        }

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException("Попытка уже отправлена.");
        }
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
            TypingTextNormalizer.NormalizeSpaces(text.Body),
            AllowHints: text.Mode == TypingMode.Practice || text.AllowHints);

    private static StudentTypingTextDocument ToBuiltInDocument(BuiltInTypingText text) =>
        new(
            text.Id,
            text.Title,
            TypingCopy.LanguageCode(text.Language),
            text.Body,
            AllowHints: true);

    private static StudentTypingCatalogItem ToBuiltInItem(BuiltInTypingText text) =>
        new(
            text.Id,
            text.Title,
            text.Body.Length);

    private static StudentTypingCatalogItem ToCustomItem(TypingText text) =>
        new(
            text.Id.ToString(),
            TypingText.DisplayTitle(text.Title),
            TypingTextNormalizer.NormalizeSpaces(text.Body).Length);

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
