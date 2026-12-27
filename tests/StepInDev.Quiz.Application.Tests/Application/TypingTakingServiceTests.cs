using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class TypingTakingServiceTests
{
    private static readonly string[] EnabledBeOnly = ["be"];

    [Test]
    public async Task GetStudentText_ReturnsReadyCustomAndBuiltIn()
    {
        var (taking, texts, builtIn, _) = Create();
        var id = await texts.Create("Кот", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        var custom = await texts.GetById(id);
        Assert.That(builtIn.TryGetById("be-warmup-01", out var warmup), Is.True);

        var customDoc = await taking.GetStudentText(custom.Code);
        var builtInDoc = await taking.GetStudentText(warmup.Code);

        Assert.That(customDoc.Id, Is.EqualTo(custom.Id.ToString()));
        Assert.That(customDoc.Title, Is.EqualTo("Кот"));
        Assert.That(customDoc.Language, Is.EqualTo("ru"));
        Assert.That(builtInDoc.Id, Is.EqualTo("be-warmup-01"));
        Assert.That(builtInDoc.Language, Is.EqualTo("be"));
    }

    [Test]
    public async Task GetStudentText_NotReadyCustom_ThrowsExactMessage()
    {
        var (taking, texts, _, _) = Create();
        var id = await texts.Create("Черновик", TypingLanguage.Ru, "«Кот сидит на окне»", folderId: null);
        var custom = await texts.GetById(id);

        var ex = Assert.ThrowsAsync<TypingTextNotReadyException>(() => taking.GetStudentText(custom.Code));
        Assert.That(ex!.Message, Is.EqualTo("Текст ещё не готов к прохождению."));
        Assert.That(
            ex.Issues,
            Does.Contain("В тексте есть символы вне раскладки RU: «, ». Нажмите «Подготовить для клавиатуры»."));
    }

    [Test]
    public async Task GetStudentCatalog_FiltersLanguagesAndSources()
    {
        var (taking, texts, _, catalog) = Create();
        var settings = await catalog.GetSettings();
        await texts.Create("Готовый", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        await catalog.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: false,
            EnableEn: false,
            EnableBe: true,
            ShowBuiltIn: true,
            ShowCustom: true));

        var document = await taking.GetStudentCatalog(settings.Code);
        Assert.That(document.EnabledLanguages, Is.EqualTo(EnabledBeOnly));
        Assert.That(document.Sections, Is.Not.Empty);
        Assert.That(document.Sections.All(section => section.Language == "be"), Is.True);
        Assert.That(document.Sections.All(section => section.Items.Count > 0), Is.True);

        var item = document.Sections[0].Items[0];
        var text = await taking.GetStudentCatalogText(settings.Code, item.Id);
        Assert.That(text.Language, Is.EqualTo("be"));
    }

    [Test]
    public async Task GetStudentCatalog_HidesCustomTextsWhenShowCustomIsOff()
    {
        var (taking, texts, _, catalog) = Create();
        var settings = await catalog.GetSettings();
        var customId = await texts.Create("Готовый", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        await catalog.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: true,
            EnableEn: true,
            EnableBe: true,
            ShowBuiltIn: true,
            ShowCustom: false));

        var document = await taking.GetStudentCatalog(settings.Code);
        Assert.That(document.Sections.Any(section => section.Key == TypingCopy.CustomSectionKey), Is.False);
        Assert.That(
            document.Sections.SelectMany(section => section.Items).Any(item => item.Id == customId.ToString()),
            Is.False);

        var ex = Assert.ThrowsAsync<TypingTextNotFoundException>(
            () => taking.GetStudentCatalogText(settings.Code, customId.ToString()));
        Assert.That(ex!.Message, Is.EqualTo($"Текст «{customId}» не найден."));
    }

    [Test]
    public async Task GetStudentCatalog_WrongCode_DoesNotCreateConfig()
    {
        var repository = new FakeTypingTextRepository();
        var taking = new TypingTakingService(repository, new FakeTypingAttemptRepository(), new BuiltInTypingTexts());

        var ex = Assert.ThrowsAsync<TypingTextNotFoundException>(() => taking.GetStudentCatalog("ABCDEF"));
        Assert.That(ex!.Message, Does.Contain("ABCDEF"));
        Assert.That(await repository.GetCatalogConfig(), Is.Null);
    }

    [Test]
    public async Task GetStudentTextAndCatalog_NormalizeExtraSpaces()
    {
        var (taking, texts, _, catalog) = Create();
        var settings = await catalog.GetSettings();
        var id = await texts.Create("Пробелы", TypingLanguage.Ru, "  Кот   сидит  на окне.  ", folderId: null);
        var custom = await texts.GetById(id);
        await catalog.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: true,
            EnableEn: false,
            EnableBe: false,
            ShowBuiltIn: false,
            ShowCustom: true));

        var doc = await taking.GetStudentText(custom.Code);
        var catalogDoc = await taking.GetStudentCatalog(settings.Code);

        Assert.That(doc.Body, Is.EqualTo("Кот сидит на окне."));
        Assert.That(catalogDoc.Sections.Single().Items.Single().CharCount, Is.EqualTo("Кот сидит на окне.".Length));
    }

    [Test]
    public async Task GetStudentCatalog_SortsCustomItemsAlphabetically()
    {
        var (taking, texts, _, catalog) = Create();
        var settings = await catalog.GetSettings();
        await texts.Create("Яблоко", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        await texts.Create("Арбуз", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        await texts.Create("Банан", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        await catalog.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: true,
            EnableEn: false,
            EnableBe: false,
            ShowBuiltIn: false,
            ShowCustom: true));

        var catalogDoc = await taking.GetStudentCatalog(settings.Code);
        var section = catalogDoc.Sections.Single();

        Assert.That(section.Key, Is.EqualTo(TypingCopy.CustomSectionKey));
        Assert.That(section.Title, Is.EqualTo("От учителя"));
        Assert.That(
            section.Items.Select(item => item.Title).ToList(),
            Is.EqualTo(["Арбуз", "Банан", "Яблоко"]));
    }

    [Test]
    public async Task GetStudentCatalog_OrdersSectionsWithCustomFirstThenCanonicalCategories()
    {
        var (taking, texts, _, catalog) = Create();
        var settings = await catalog.GetSettings();
        await texts.Create("От учителя тест", TypingLanguage.Ru, "Кот сидит на тёплом окне.", folderId: null);
        await catalog.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: true,
            EnableEn: false,
            EnableBe: false,
            ShowBuiltIn: true,
            ShowCustom: true));

        var catalogDoc = await taking.GetStudentCatalog(settings.Code);

        Assert.That(
            catalogDoc.Sections.Select(section => (section.Key, section.Title)).ToList(),
            Is.EqualTo(new (string Key, string Title)[]
            {
                ("custom", "От учителя"),
                ("touch_typing", "Десять пальцев"),
                ("warmup", "Разминка"),
                ("general", "Тексты"),
                ("informatics", "Информатика"),
                ("hard", "Сложные")
            }));
    }

    [Test]
    public void TypingCopy_CoversEveryCategoryOnceWithValidCodesAndLabels()
    {
        var allCategories = Enum.GetValues<TypingCategory>();
        Assert.That(TypingCopy.CategoryOrder, Is.EquivalentTo(allCategories));
        Assert.That(TypingCopy.CategoryOrder, Is.Unique);

        var codes = new HashSet<string>(StringComparer.Ordinal);
        var labels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in allCategories)
        {
            var code = TypingCopy.CategoryCode(category);
            var label = TypingCopy.CategoryLabel(category);

            Assert.That(code, Is.Not.Empty);
            Assert.That(code, Is.Not.EqualTo(TypingCopy.CustomSectionKey));
            Assert.That(codes.Add(code), Is.True, $"Duplicate code: {code}");
            Assert.That(TypingCopy.TryParseCategory(code, out var parsed), Is.True);
            Assert.That(parsed, Is.EqualTo(category));

            Assert.That(label, Is.Not.Empty);
            Assert.That(labels.Add(label), Is.True, $"Duplicate label: {label}");
        }

        const TypingCategory invalid = (TypingCategory)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => TypingCopy.CategoryCode(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => TypingCopy.CategoryLabel(invalid));
    }

    private static (
        TypingTakingService Taking,
        TypingTextService Texts,
        BuiltInTypingTexts BuiltIn,
        TypingCatalogService Catalog) Create()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeTypingTextRepository();
        var builtIn = new BuiltInTypingTexts();
        var joinCodes = new JoinCodeService(
            new FakeJoinCodeRepository(
                new FakeQuizRepository(),
                new FakeCrosswordRepository(),
                repository),
            builtIn,
            new BuiltInCrosswords());
        var texts = new TypingTextService(repository, builtIn, time, joinCodes);
        var catalog = new TypingCatalogService(repository, joinCodes, time);
        var taking = new TypingTakingService(repository, new FakeTypingAttemptRepository(), builtIn);
        return (taking, texts, builtIn, catalog);
    }
}
