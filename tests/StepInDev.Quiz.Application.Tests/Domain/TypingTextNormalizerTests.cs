using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class TypingTextNormalizerTests
{
    private static readonly char[] ExpectedLatinOffRu = ['H', 'e', 'l', 'o'];
    private static readonly char[] ExpectedNumeroOffEn = ['№'];
    private static readonly char[] ExpectedApostropheOffRu = ['\''];

    [Test]
    public void NormalizeForKeyboard_MapsTypographyAndWhitespace()
    {
        var normalized = TypingTextNormalizer.NormalizeForKeyboard(
            "«Кот» — тире… и\u00A0пробел\nещё",
            TypingLanguage.Ru);

        Assert.That(normalized, Is.EqualTo("\"Кот\" - тире... и пробел ещё"));
    }

    [Test]
    public void NormalizeForKeyboard_MapsNumeroOnlyForEnglish()
    {
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("№ 5", TypingLanguage.En),
            Is.EqualTo("# 5"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("№ 5", TypingLanguage.Ru),
            Is.EqualTo("№ 5"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("№ 5", TypingLanguage.Be),
            Is.EqualTo("№ 5"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Кот `сидит`", TypingLanguage.Ru),
            Is.EqualTo("Кот `сидит`"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Кот `сядзіць`", TypingLanguage.Be),
            Is.EqualTo("Кот 'сядзіць'"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Кот’ сидит на окне.", TypingLanguage.Ru),
            Is.EqualTo("Кот сидит на окне."));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Сям’я сядзела дома.", TypingLanguage.Be),
            Is.EqualTo("Сям'я сядзела дома."));
    }

    [Test]
    public void CanImproveByNormalize_WhenNormalizeRewritesOffLayoutChars()
    {
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("«Кот сидит»", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Task № 14 needs practice.", TypingLanguage.En), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот’ Hello!!!!", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот’ сидит на окне.", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Hello, world!!!!", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот' сидит на окне.", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот `сидит` на окне.", TypingLanguage.Ru), Is.False);
    }

    [Test]
    public void IsPureLayoutText_AcceptsAndRejectsByLanguage()
    {
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello, world!", TypingLanguage.En), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Привет, мир!", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText(@"путь\к файлу", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Прывітанне, свет!", TypingLanguage.Be), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText(@"шлях\да файла", TypingLanguage.Be), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello мир", TypingLanguage.En), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Прывітанне", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("привет", TypingLanguage.Be), Is.False);
    }

    [Test]
    public void FindOffLayoutChars_UsesTheTextLanguage()
    {
        Assert.That(
            TypingTextNormalizer.FindOffLayoutChars("Hello", TypingLanguage.Ru),
            Is.EqualTo(ExpectedLatinOffRu));
        Assert.That(
            TypingTextNormalizer.FindOffLayoutChars("Task № 14", TypingLanguage.En),
            Is.EqualTo(ExpectedNumeroOffEn));
        Assert.That(
            TypingTextNormalizer.FindOffLayoutChars("Кот' сидит", TypingLanguage.Ru),
            Is.EqualTo(ExpectedApostropheOffRu));
        Assert.That(TypingTextNormalizer.FindOffLayoutChars("Кот' сядзіць", TypingLanguage.Be), Is.Empty);
    }

    [TestCase(null, 0, 0)]
    [TestCase(0, 0, 0)]
    [TestCase(80, 80, 60)]
    [TestCase(106, 106, 80)]
    public void ComputeStats_EstimatesDurationAt80CharsPerMinute(int? length, int expectedChars, int expectedSeconds)
    {
        var body = length is null ? null : new string('а', length.Value);

        var stats = TypingTextNormalizer.ComputeStats(body);

        Assert.That(stats.CharCount, Is.EqualTo(expectedChars));
        Assert.That(stats.EstimatedSeconds, Is.EqualTo(expectedSeconds));
    }

    [Test]
    public void NormalizeSpaces_TrimsAndCollapsesOnlyAsciiSpaces()
    {
        Assert.That(TypingTextNormalizer.NormalizeSpaces(null), Is.Empty);
        Assert.That(
            TypingTextNormalizer.NormalizeSpaces("  Кот   сидит  на окне.  "),
            Is.EqualTo("Кот сидит на окне."));
        Assert.That(
            TypingTextNormalizer.NormalizeSpaces("  «Кот»   —\tокно  "),
            Is.EqualTo("«Кот» —\tокно"));
    }

    [Test]
    public void NormalizeForKeyboard_HandlesFormCInvisiblesAndExtraUnicodeTypography()
    {
        var decomposedRu = "май\u0301 и\u0306 е\u0308".Normalize(System.Text.NormalizationForm.FormD);
        var normalizedRu = TypingTextNormalizer.NormalizeForKeyboard(decomposedRu, TypingLanguage.Ru);
        Assert.That(normalizedRu, Is.EqualTo("май й ё"));

        var decomposedBe = "у\u0306".Normalize(System.Text.NormalizationForm.FormD);
        Assert.That(TypingTextNormalizer.NormalizeForKeyboard(decomposedBe, TypingLanguage.Be), Is.EqualTo("ў"));

        var artifacts = "\uFEFFтест\u00ADсло\u200Bво\u0301\u2010один\u2012два\u2015три\u2002\u2003четыре";
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard(artifacts, TypingLanguage.Ru),
            Is.EqualTo("тестслово-один-два-три четыре"));
    }

    [Test]
    public void CanImproveByNormalize_AllowsOverLimitWhenLengthShrinks()
    {
        var overLimitWithSpaces = new string('а', TypingLimits.MaxBodyLength) + "   ";
        Assert.That(TypingTextNormalizer.CanImproveByNormalize(overLimitWithSpaces, TypingLanguage.Ru), Is.True);

        var overLimitClean = new string('а', TypingLimits.MaxBodyLength + 1);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize(overLimitClean, TypingLanguage.Ru), Is.False);
    }

    [Test]
    public void DiagnoseLayout_DeduplicatesCrlfAndSeparatesLineBreaks()
    {
        var crlf = TypingReadiness.DiagnoseLayout("Первая строка\r\nвторая строка.", TypingLanguage.Ru);
        Assert.That(crlf.HasLineBreaksOrTabs, Is.True);
        Assert.That(crlf.HasOffLayoutChars, Is.False);
        Assert.That(crlf.HasManualOffLayoutChars, Is.False);
        Assert.That(
            crlf.Summary,
            Is.EqualTo("В тренажёре текст набирается в одну строку — переносы строк нужно заменить пробелами. Нажмите «Подготовить для клавиатуры»."));

        var tabOnly = TypingReadiness.DiagnoseLayout("Первая\tвторая строка.", TypingLanguage.Ru);
        Assert.That(
            tabOnly.Summary,
            Is.EqualTo("В тренажёре текст набирается в одну строку — табуляцию нужно заменить пробелами. Нажмите «Подготовить для клавиатуры»."));

        var both = TypingReadiness.DiagnoseLayout("Первая\r\n\tвторая строка.", TypingLanguage.Ru);
        Assert.That(
            both.Summary,
            Is.EqualTo("В тренажёре текст набирается в одну строку — переносы строк и табуляцию нужно заменить пробелами. Нажмите «Подготовить для клавиатуры»."));
    }

    [Test]
    public void DiagnoseLayout_LabelsScriptsInvisiblesAndTruncatesOverSix()
    {
        var homoglyph = TypingReadiness.DiagnoseLayout("Привет мир e и\u00A0тест\u00ADдом\u0301\u2003и\u0306", TypingLanguage.Ru);
        Assert.That(homoglyph.Summary, Does.Contain("e (лат.)"));
        Assert.That(homoglyph.Summary, Does.Contain("неразрывный пробел"));
        Assert.That(homoglyph.Summary, Does.Contain("мягкий перенос"));
        Assert.That(homoglyph.Summary, Does.Contain("знак ударения"));
        Assert.That(homoglyph.Summary, Does.Contain("специальный пробел"));
        Assert.That(homoglyph.Summary, Does.Contain("диакритический знак"));

        var beInRu = TypingReadiness.DiagnoseLayout("Привет і тут.", TypingLanguage.Ru);
        Assert.That(beInRu.Summary, Does.Contain("і (бел.)"));

        var ruInBe = TypingReadiness.DiagnoseLayout("Прывітанне и тут.", TypingLanguage.Be);
        Assert.That(ruInBe.Summary, Does.Contain("и (рус.)"));

        var cyrInEn = TypingReadiness.DiagnoseLayout("Hello world а.", TypingLanguage.En);
        Assert.That(cyrInEn.Summary, Does.Contain("а (кир.)"));

        var many = TypingReadiness.DiagnoseLayout("Привет @#$^&~<>.", TypingLanguage.Ru);
        Assert.That(many.Summary, Does.Contain(" и ещё 2"));
    }

    [Test]
    public void FindNextOffLayoutIndex_AdvancesAndWrapsManualOffenders()
    {
        var text = "Привет\ne мир @ тут e.";
        var first = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, 0, preferManual: true);
        Assert.That(first, Is.EqualTo(text.IndexOf('e')));

        var second = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, first + 1, preferManual: true);
        Assert.That(second, Is.EqualTo(text.IndexOf('@')));

        var third = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, second + 1, preferManual: true);
        Assert.That(third, Is.EqualTo(text.LastIndexOf('e')));

        var wrapped = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, third + 1, preferManual: true);
        Assert.That(wrapped, Is.EqualTo(first));

        var onlyBreak = "Первая\nвторая строка.";
        Assert.That(
            TypingTextNormalizer.FindNextOffLayoutIndex(onlyBreak, TypingLanguage.Ru, 0, preferManual: true),
            Is.EqualTo(-1));
    }

    [Test]
    public void FindNextOffLayoutIndex_AndDiagnoseLayout_HandleEmojiSurrogatesWithoutThrowing()
    {
        var text = "Привет 😀 и 🔥\uFE0F!";
        var smileIndex = text.IndexOf("😀", StringComparison.Ordinal);
        var fireIndex = text.IndexOf("🔥", StringComparison.Ordinal);

        var first = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, 0, preferManual: true);
        var second = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, first + 2, preferManual: true);
        var variation = TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Ru, fireIndex + 2, preferManual: true);

        Assert.That(first, Is.EqualTo(smileIndex));
        Assert.That(second, Is.EqualTo(fireIndex));
        Assert.That(variation, Is.EqualTo(fireIndex + 2));

        var diagnosis = TypingReadiness.DiagnoseLayout(text, TypingLanguage.Ru);
        Assert.That(diagnosis.Summary, Does.Contain("😀"));
        Assert.That(diagnosis.Summary, Does.Contain("🔥"));
        Assert.That(diagnosis.Summary, Does.Not.Contain("U+D83D"));
    }

    [Test]
    public void CanImproveByNormalize_OverLimit_RequiresShrinkingLength()
    {
        var sameLength = new string('а', TypingLimits.MaxBodyLength - 1) + "«»";
        var lengthening = new string('а', TypingLimits.MaxBodyLength) + "…";
        var shrinking = new string('а', TypingLimits.MaxBodyLength) + "   ";

        Assert.That(TypingTextNormalizer.CanImproveByNormalize(sameLength, TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize(lengthening, TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize(shrinking, TypingLanguage.Ru), Is.True);
    }

    [Test]
    public void NormalizeForKeyboard_StripsStressMarkBeforeFormC()
    {
        Assert.That(TypingTextNormalizer.NormalizeForKeyboard("cafe\u0301", TypingLanguage.En), Is.EqualTo("cafe"));
        var diagnosis = TypingReadiness.DiagnoseLayout("cafe\u0301", TypingLanguage.En);
        Assert.That(diagnosis.CanNormalize, Is.True);
        Assert.That(diagnosis.HasManualOffLayoutChars, Is.False);
    }

    [Test]
    public void UnpairedSurrogate_DoesNotThrowAndFormatsAsCodePoint()
    {
        var body = "Привет \uD83D мир!";
        var diagnosis = TypingReadiness.DiagnoseLayout(body, TypingLanguage.Ru);
        Assert.That(diagnosis.Summary, Does.Contain("служебный символ (U+D83D)"));
        Assert.That(TypingTextNormalizer.FindNextOffLayoutIndex(body, TypingLanguage.Ru, 0), Is.EqualTo(body.IndexOf('\uD83D')));
        var draft = TypingText.Create("Тест", TypingLanguage.Ru, body, null, TimeProvider.System, "AAAAAA");
        Assert.That(TypingReadiness.Check(draft).IsReady, Is.False);
    }

    [Test]
    public void FindNextOffLayoutIndex_SkipsDecomposedRussianShortIInBelarusian()
    {
        var text = "и\u0306 @";
        Assert.That(
            TypingTextNormalizer.FindNextOffLayoutIndex(text, TypingLanguage.Be, 0, preferManual: true),
            Is.EqualTo(text.IndexOf('@')));
    }

    [Test]
    public void DiagnoseLayout_MixedLineBreaksTabsAndOffLayout_MentionsBoth()
    {
        var diagnosis = TypingReadiness.DiagnoseLayout("Привет\n\t@", TypingLanguage.Ru);
        Assert.That(diagnosis.Summary, Does.Contain("переносы строк, табуляция и символы"));
    }

    [Test]
    public void CanImproveByNormalize_RejectsFormCSwapAndExpansionPastLimit()
    {
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("а\u0308", TypingLanguage.Ru), Is.False);

        var expandsPastLimit = new string('а', TypingLimits.MaxBodyLength - 1) + "…";
        Assert.That(TypingTextNormalizer.CanImproveByNormalize(expandsPastLimit, TypingLanguage.Ru), Is.False);
    }

    [Test]
    public void FindNextOffLayoutIndex_HandlesArtifactBetweenCombiningPairAndLowSurrogateStart()
    {
        var decomposed = "и\u0301\u0306 @";
        Assert.That(
            TypingTextNormalizer.FindNextOffLayoutIndex(decomposed, TypingLanguage.Ru, 0, preferManual: true),
            Is.EqualTo(decomposed.IndexOf('@')));
        Assert.That(
            TypingTextNormalizer.FindNextOffLayoutIndex(decomposed, TypingLanguage.Be, 0, preferManual: true),
            Is.EqualTo(decomposed.IndexOf('@')));

        var emoji = "Привет 😀 мир!";
        var emojiStart = emoji.IndexOf("😀", StringComparison.Ordinal);
        Assert.That(
            TypingTextNormalizer.FindNextOffLayoutIndex(emoji, TypingLanguage.Ru, emojiStart + 1, preferManual: true),
            Is.EqualTo(emojiStart));
    }
}
