using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class TypingTextTests
{
    private static readonly StubTimeProvider Time =
        new(new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero));

    [Test]
    public void Create_AllowsEmptyDraftBody()
    {
        var text = TypingText.Create("Черновик", TypingLanguage.Ru, string.Empty, null, Time, "AAAAAA");

        Assert.That(text.Body, Is.Empty);
        Assert.That(text.Title, Is.EqualTo("Черновик"));
        Assert.That(TypingReadiness.Check(text).IsReady, Is.False);
    }

    [Test]
    public void Create_RejectsTooLongTitleAndBody()
    {
        var title = new string('а', TypingLimits.MaxTitleLength + 1);
        var body = new string('а', TypingLimits.MaxBodyLength + 1);

        var titleEx = Assert.Throws<InvalidTypingTextException>(
            () => TypingText.Create(title, TypingLanguage.Ru, "текст текст", null, Time, "AAAAAA"));
        var bodyEx = Assert.Throws<InvalidTypingTextException>(
            () => TypingText.Create("Текст", TypingLanguage.Ru, body, null, Time, "AAAAAA"));

        Assert.That(titleEx!.Message, Is.EqualTo("Название текста не должно превышать 120 символов."));
        Assert.That(bodyEx!.Message, Is.EqualTo("Текст не должен превышать 4000 символов."));
    }

    [Test]
    public void Create_RejectsInvalidCode()
    {
        var ex = Assert.Throws<InvalidTypingTextException>(
            () => TypingText.Create("Текст", TypingLanguage.Ru, "текст текст", null, Time, "OOOOOO"));

        Assert.That(ex!.Message, Is.EqualTo("Некорректный код текста."));
    }

    [Test]
    public void Readiness_RejectsShortAndUntypableBodies()
    {
        var shortText = TypingText.Create("Короткий", TypingLanguage.Ru, "кот", null, Time, "AAAAAA");
        var fancy = TypingText.Create("Кавычки", TypingLanguage.Ru, "«Кот сидит на окне»", null, Time, "BBBBBB");
        var ready = TypingText.Create("Готовый", TypingLanguage.Ru, "Кот сидит на окне.", null, Time, "CCCCCC");

        var shortResult = TypingReadiness.Check(shortText);
        var fancyResult = TypingReadiness.Check(fancy);
        var readyResult = TypingReadiness.Check(ready);

        Assert.That(shortResult.IsReady, Is.False);
        Assert.That(shortResult.Issues, Does.Contain("Текст должен содержать минимум 10 символов."));
        Assert.That(fancyResult.IsReady, Is.False);
        Assert.That(
            fancyResult.Issues[0],
            Is.EqualTo("В тексте есть символы вне раскладки RU: «, ». Нажмите «Нормализовать для клавиатуры»."));
        Assert.That(readyResult.IsReady, Is.True);
        Assert.That(readyResult.Issues, Is.Empty);
    }

    [Test]
    public void Readiness_RejectsCharactersMissingFromTheTextLayout()
    {
        var latinInRu = TypingText.Create("Hello", TypingLanguage.Ru, "Hello, world!!!!", null, Time, "AAAAAA");
        var numeroInEn = TypingText.Create("Task", TypingLanguage.En, "Task № 14 needs 25% of 80.", null, Time, "BBBBBB");
        var apostropheInRu = TypingText.Create("Quote", TypingLanguage.Ru, "Кот' сидит на окне.", null, Time, "CCCCCC");
        var atInRu = TypingText.Create("Mail", TypingLanguage.Ru, "Пишите на адрес a@b.", null, Time, "DDDDDD");
        var english = TypingText.Create("Hello", TypingLanguage.En, "Hello, world!!!!", null, Time, "EEEEEE");

        Assert.That(TypingReadiness.Check(latinInRu).IsReady, Is.False);
        Assert.That(TypingReadiness.Check(numeroInEn).IsReady, Is.False);
        Assert.That(TypingReadiness.Check(apostropheInRu).IsReady, Is.False);
        Assert.That(TypingReadiness.Check(atInRu).IsReady, Is.False);
        Assert.That(TypingReadiness.Check(english).IsReady, Is.True);
        Assert.That(
            TypingReadiness.Check(latinInRu).Issues[0],
            Is.EqualTo(
                "Похоже, текст на языке English (EN), а выбрана раскладка RU. Переключите язык текста или уберите символы вне раскладки: H (лат.), e (лат.), l (лат.), o (лат.), w (лат.), r (лат.) и ещё 1."));
        Assert.That(
            TypingReadiness.Check(numeroInEn).Issues[0],
            Does.Contain("Нажмите «Нормализовать для клавиатуры»."));
        Assert.That(
            TypingReadiness.Check(apostropheInRu).Issues[0],
            Does.Contain("Уберите их или смените язык текста."));
        Assert.That(
            TypingReadiness.LayoutIssue("Кот’ Hello!!!!", TypingLanguage.Ru),
            Is.EqualTo(
                "В тексте есть символы вне раскладки RU: ’, H (лат.), e (лат.), l (лат.), o (лат.). Нажмите «Нормализовать для клавиатуры», затем уберите оставшиеся символы или смените язык текста."));
        var typographicApostrophe = TypingText.Create(
            "Кот",
            TypingLanguage.Ru,
            "Кот’ сидит на окне.",
            null,
            Time,
            "FFFFFF");
        Assert.That(TypingReadiness.Check(typographicApostrophe).IsReady, Is.False);
        Assert.That(
            TypingReadiness.Check(typographicApostrophe).Issues[0],
            Is.EqualTo("В тексте есть символы вне раскладки RU: ’. Нажмите «Нормализовать для клавиатуры»."));
        var slash = TypingText.Create("Путь", TypingLanguage.Ru, @"Откройте файл путь\кот.", null, Time, "GGGGGG");
        Assert.That(TypingReadiness.Check(slash).IsReady, Is.True);
    }

    [Test]
    public void Folder_RequiresName()
    {
        var ex = Assert.Throws<InvalidTypingTextException>(() => TypingFolder.Create("  ", Time));
        Assert.That(ex!.Message, Is.EqualTo("Нужно название папки."));
    }
}
