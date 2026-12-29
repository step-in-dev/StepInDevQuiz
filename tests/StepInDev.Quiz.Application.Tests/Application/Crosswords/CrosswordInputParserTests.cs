using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordInputParserTests
{
    [Test]
    public void Parse_AcceptsEmDashEnDashHyphenAndTabSeparators()
    {
        var text = string.Join(
            '\n',
            "кот — домашнее животное",
            "пёс – друг человека",
            "лось - лесной житель",
            "рысь\tхищник");

        var result = CrosswordInputParser.Parse(text);

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries, Has.Count.EqualTo(4));
        Assert.That(result.Entries[0], Is.EqualTo(new CrosswordEntry("КОТ", "домашнее животное")));
        Assert.That(result.Entries[1], Is.EqualTo(new CrosswordEntry("ПЁС", "друг человека")));
        Assert.That(result.Entries[2], Is.EqualTo(new CrosswordEntry("ЛОСЬ", "лесной житель")));
        Assert.That(result.Entries[3], Is.EqualTo(new CrosswordEntry("РЫСЬ", "хищник")));
    }

    [Test]
    public void Parse_PreservesYoAndSkipsBlankLines()
    {
        var result = CrosswordInputParser.Parse("ёжик — колючий\n\n\nмедведь — бурый");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries, Has.Count.EqualTo(2));
        Assert.That(result.Entries[0].Answer, Is.EqualTo("ЁЖИК"));
        Assert.That(result.Entries[1].Answer, Is.EqualTo("МЕДВЕДЬ"));
    }

    private static readonly string[] ExpectedMultilingualAnswers =
    [
        "КАМП'ЮТАР",
        "АБ'ЁМ",
        "ПАМ'ЯТЬ",
        "ЗВ'ЯЗОК",
        "ЇЖА",
        "ЄНОТ",
        "ҐАНОК",
        "ALGORITHM",
        "CODIGO",
        "DISEÑO",
        "PINGUINO"
    ];

    [Test]
    public void Parse_AcceptsMultilingualBelarusianUkrainianEnglishAndSpanishWords()
    {
        var text = string.Join(
            '\n',
            "камп’ютар — прылада",
            "аб'ём — велічыня",
            "пам'ять — збереження",
            "зв'язок — з'єднання",
            "їжа — страва",
            "єнот — тварина",
            "ґанок — вхід",
            "algorithm — step-by-step procedure",
            "código — instrucciones",
            "diseño — plan visual",
            "pingüino — ave marina");

        var result = CrosswordInputParser.Parse(text);

        Assert.That(result.Errors, Is.Empty);
        Assert.That(
            result.Entries.Select(e => e.Answer),
            Is.EqualTo(ExpectedMultilingualAnswers));
    }

    [Test]
    public void Parse_NormalizesNfdDecomposedDiacritics()
    {
        var result = CrosswordInputParser.Parse("co\u0301digo — code\ndisen\u0303o — design\nи\u0306од — element");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries.Select(e => e.Answer), Is.EqualTo(ExpectedNfdAnswers));
    }

    private static readonly string[] ExpectedNfdAnswers = ["CODIGO", "DISEÑO", "ЙОД"];

    [Test]
    public void Parse_SeparatorOnlyWord_ReportsError()
    {
        var result = CrosswordInputParser.Parse("-- — тире");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Строка 1: слово должно содержать хотя бы одну букву или цифру."));
    }

    [Test]
    public void Parse_UnspacedEmDashWithOnlySeparators_DoesNotTreatAsIdentifier()
    {
        var inspection = CrosswordInputParser.InspectForClueFill("-—-");

        Assert.That(inspection.WordsNeedingClue, Is.Empty);
        Assert.That(inspection.Errors, Has.Exactly(1).Items);
    }

    [TestCase("КОТ—-", "-")]
    [TestCase("КОТ—'", "'")]
    public void Parse_UnspacedEmDashWithSingleSeparatorSuffix_SplitsOnDash(string input, string expectedClue)
    {
        var inspection = CrosswordInputParser.InspectForClueFill(input);

        Assert.That(inspection.Errors, Is.Empty);
        Assert.That(inspection.WordsNeedingClue, Is.Empty);
        Assert.That(inspection.FilledEntries, Is.EqualTo(new[] { new CrosswordEntry("КОТ", expectedClue) }));
    }

    [Test]
    public void Parse_MissingDescription_ReportsLineError()
    {
        var result = CrosswordInputParser.Parse("кот");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Строка 1: нет описания — используйте формат «слово — описание»."));
    }

    [TestCase("кот — ")]
    [TestCase("кот - ")]
    [TestCase("кот\t")]
    [TestCase("кот —")]
    [TestCase("кот -")]
    public void Parse_EmptyClue_ReportsEmptyDescription(string line)
    {
        var result = CrosswordInputParser.Parse(line);

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(result.Errors[0], Is.EqualTo("Строка 1: пустое описание."));
    }

    [Test]
    public void Parse_FormatOnlyClue_ReportsEmptyDescription()
    {
        var result = CrosswordInputParser.Parse("кот — \u200B");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(result.Errors[0], Is.EqualTo("Строка 1: пустое описание."));
    }

    [Test]
    public void Parse_TooLongClue_ReportsError()
    {
        var clue = new string('а', CrosswordLimits.MaxClueLength + 1);
        var result = CrosswordInputParser.Parse($"кот — {clue}");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo(
                $"Строка 1: описание слишком длинное — максимум {CrosswordLimits.MaxClueLength} символов."));
    }

    [Test]
    public void Parse_AcceptsGreekLetters()
    {
        var result = CrosswordInputParser.Parse("ΑΒΓΔ — греческие буквы");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries, Has.Count.EqualTo(1));
        Assert.That(result.Entries[0].Answer, Is.EqualTo("ΑΒΓΔ"));
    }

    [Test]
    public void Parse_MultiWordAnswer_ReportsError()
    {
        var result = CrosswordInputParser.Parse("белый кот — животное");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Строка 1: ответ должен быть одним словом без пробелов."));
    }

    [Test]
    public void Parse_AcceptsDigitsAndHyphens()
    {
        var result = CrosswordInputParser.Parse("wifi-6 - стандарт\ni9 - процессор");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries, Has.Count.EqualTo(2));
        Assert.That(result.Entries[0], Is.EqualTo(new CrosswordEntry("WIFI-6", "стандарт")));
        Assert.That(result.Entries[1], Is.EqualTo(new CrosswordEntry("I9", "процессор")));
    }

    [Test]
    public void Parse_NormalizesEnAndEmDashesInWordToHyphen()
    {
        var result = CrosswordInputParser.Parse("covid—19 — болезнь\ncovid–19b - штамм");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries[0].Answer, Is.EqualTo("COVID-19"));
        Assert.That(result.Entries[1].Answer, Is.EqualTo("COVID-19B"));
    }

    [Test]
    public void Parse_UnspacedEmDash_SplitsWordFromClue()
    {
        var result = CrosswordInputParser.Parse("процессор—чип");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries, Has.Count.EqualTo(1));
        Assert.That(result.Entries[0], Is.EqualTo(new CrosswordEntry("ПРОЦЕССОР", "чип")));
    }

    [Test]
    public void Parse_UnspacedEmDashWithSpacedClue_SplitsOnTypographicDash()
    {
        var result = CrosswordInputParser.Parse("процессор—главная микросхема");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(
            result.Entries[0],
            Is.EqualTo(new CrosswordEntry("ПРОЦЕССОР", "главная микросхема")));
    }

    [Test]
    public void Parse_UnspacedEmDashTrailingSpace_ReportsEmptyDescriptionWithoutCrashing()
    {
        var result = CrosswordInputParser.Parse("КОТ— ");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(result.Errors[0], Is.EqualTo("Строка 1: пустое описание."));
    }

    [Test]
    public void Parse_UnspacedTrailingEmDash_ReportsEmptyDescription()
    {
        var result = CrosswordInputParser.Parse("процессор—");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(result.Errors[0], Is.EqualTo("Строка 1: пустое описание."));
    }

    [Test]
    public void Parse_UnspacedEmDashHyphenatedIdentifier_KeepsWord()
    {
        var result = CrosswordInputParser.Parse("covid—19");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Строка 1: нет описания — используйте формат «слово — описание»."));
    }

    [Test]
    public void Parse_UnspacedEmDashCompound_SplitsBecauseHyphenIsTheWordMark()
    {
        var result = CrosswordInputParser.Parse("юго—запад");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries[0], Is.EqualTo(new CrosswordEntry("ЮГО", "запад")));
    }

    [Test]
    public void Parse_AsciiHyphen_IsNotASeparator()
    {
        var result = CrosswordInputParser.Parse("wifi-6");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Строка 1: нет описания — используйте формат «слово — описание»."));
    }

    [Test]
    public void Parse_SpacedSeparatorWinsOverUnspacedTypographicDash()
    {
        var result = CrosswordInputParser.Parse("covid—19 — болезнь");

        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Entries[0], Is.EqualTo(new CrosswordEntry("COVID-19", "болезнь")));
    }

    [Test]
    public void Parse_OtherPunctuation_ReportsError()
    {
        var result = CrosswordInputParser.Parse("кот! — животное");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Строка 1: слово может содержать только буквы, цифры, дефис и апостроф."));
    }

    [Test]
    public void Parse_TooShortWord_ReportsError()
    {
        var result = CrosswordInputParser.Parse("я — местоимение");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo($"Строка 1: слово слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы."));
    }

    [Test]
    public void Parse_TooLongWord_ReportsError()
    {
        var word = new string('а', CrosswordLimits.MaxWordLength + 1);
        var result = CrosswordInputParser.Parse($"{word} — длинное");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo($"Строка 1: слово слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв."));
    }

    [Test]
    public void Parse_TooManyWords_ReportsError()
    {
        var lines = Enumerable.Range(1, CrosswordLimits.MaxWords + 1)
            .Select(i => $"слово{ToLetters(i)} — описание {i}");
        var result = CrosswordInputParser.Parse(string.Join('\n', lines));

        Assert.That(result.Errors, Does.Contain($"Слишком много слов — максимум {CrosswordLimits.MaxWords}."));
    }

    [Test]
    public void Parse_DuplicateAnswers_ReportsError()
    {
        var result = CrosswordInputParser.Parse("кот — один\nКОТ — два");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(result.Errors[0], Is.EqualTo("Строка 2: слово «КОТ» уже указано."));
    }

    [Test]
    public void Parse_EmptyInput_ReportsError()
    {
        var result = CrosswordInputParser.Parse("  \n  ");

        Assert.That(result.Errors, Has.Exactly(1).Items);
        Assert.That(
            result.Errors[0],
            Is.EqualTo("Введите хотя бы одно слово в формате «слово — описание»."));
    }

    [Test]
    public void HasWordsWithoutClue_Empty_IsFalse()
    {
        Assert.That(CrosswordInputParser.HasWordsWithoutClue("  \n  "), Is.False);
    }

    [Test]
    public void HasWordsWithoutClue_AllFilled_IsFalse()
    {
        Assert.That(
            CrosswordInputParser.HasWordsWithoutClue("кот — домашнее животное\nпёс - друг"),
            Is.False);
    }

    [TestCase("процессор")]
    [TestCase("процессор —")]
    [TestCase("процессор - ")]
    [TestCase("процессор\t")]
    [TestCase("кот — животное\nмонитор")]
    public void HasWordsWithoutClue_MissingClue_IsTrue(string text)
    {
        Assert.That(CrosswordInputParser.HasWordsWithoutClue(text), Is.True);
    }

    [Test]
    public void InspectForClueFill_UnspacedEmDashClue_IsFilled()
    {
        var inspection = CrosswordInputParser.InspectForClueFill("процессор—чип");

        Assert.That(inspection.Errors, Is.Empty);
        Assert.That(inspection.WordsNeedingClue, Is.Empty);
        Assert.That(inspection.FilledEntries, Has.Count.EqualTo(1));
        Assert.That(inspection.FilledEntries[0], Is.EqualTo(new CrosswordEntry("ПРОЦЕССОР", "чип")));
        Assert.That(CrosswordInputParser.HasWordsWithoutClue("процессор—чип"), Is.False);
    }

    [Test]
    public void InspectForClueFill_UnspacedEmDashHyphenatedIdentifier_NeedsClue()
    {
        var inspection = CrosswordInputParser.InspectForClueFill("covid—19");

        Assert.That(inspection.Errors, Is.Empty);
        Assert.That(inspection.FilledEntries, Is.Empty);
        Assert.That(inspection.WordsNeedingClue, Has.Count.EqualTo(1));
        Assert.That(inspection.WordsNeedingClue[0], Is.EqualTo("COVID-19"));
        Assert.That(CrosswordInputParser.HasWordsWithoutClue("covid—19"), Is.True);
    }

    [Test]
    public void InspectForClueFill_UnspacedEmDashSingleCharSuffix_NeedsClue()
    {
        var inspection = CrosswordInputParser.InspectForClueFill("usb—c");

        Assert.That(inspection.Errors, Is.Empty);
        Assert.That(inspection.WordsNeedingClue, Has.Count.EqualTo(1));
        Assert.That(inspection.WordsNeedingClue[0], Is.EqualTo("USB-C"));
    }

    [Test]
    public void InspectForClueFill_CollectsBareWordsAndEmptyClues()
    {
        var inspection = CrosswordInputParser.InspectForClueFill(
            "кот — домашнее животное\nпроцессор\nмонитор —\n");

        Assert.That(inspection.Errors, Is.Empty);
        Assert.That(inspection.FilledEntries, Has.Count.EqualTo(1));
        Assert.That(inspection.FilledEntries[0], Is.EqualTo(new CrosswordEntry("КОТ", "домашнее животное")));
        Assert.That(inspection.WordsNeedingClue, Has.Count.EqualTo(2));
        Assert.That(inspection.WordsNeedingClue[0], Is.EqualTo("ПРОЦЕССОР"));
        Assert.That(inspection.WordsNeedingClue[1], Is.EqualTo("МОНИТОР"));
    }

    [Test]
    public void InspectForClueFill_InvalidWordWithoutClue_ReportsError()
    {
        var inspection = CrosswordInputParser.InspectForClueFill("белый кот");

        Assert.That(inspection.WordsNeedingClue, Is.Empty);
        Assert.That(inspection.Errors, Has.Exactly(1).Items);
        Assert.That(
            inspection.Errors[0],
            Is.EqualTo("Строка 1: ответ должен быть одним словом без пробелов."));
    }

    [Test]
    public void InspectForClueFill_DuplicateOfFilledWord_ReportsError()
    {
        var inspection = CrosswordInputParser.InspectForClueFill("кот — животное\nКОТ");

        Assert.That(inspection.FilledEntries, Has.Count.EqualTo(1));
        Assert.That(inspection.WordsNeedingClue, Is.Empty);
        Assert.That(inspection.Errors[0], Is.EqualTo("Строка 2: слово «КОТ» уже указано."));
    }

    [Test]
    public void InspectForClueFill_TooManyWords_ReportsError()
    {
        var filled = Enumerable.Range(1, CrosswordLimits.MaxWords)
            .Select(i => $"слово{ToLetters(i)} — описание {i}");
        var text = string.Join('\n', filled) + "\nещё";

        var inspection = CrosswordInputParser.InspectForClueFill(text);

        Assert.That(inspection.Errors, Does.Contain($"Слишком много слов — максимум {CrosswordLimits.MaxWords}."));
    }

    [Test]
    public void MergeGeneratedClues_FillsMissingAndKeepsExisting()
    {
        var original = "кот — домашнее животное\nпроцессор\nмонитор —\n";
        var merged = CrosswordInputParser.MergeGeneratedClues(
            original,
            [
                new CrosswordEntry("ПРОЦЕССОР", "главная микросхема"),
                new CrosswordEntry("МОНИТОР", "устройство вывода")
            ]);

        Assert.That(
            merged,
            Is.EqualTo(
                "кот — домашнее животное\nПРОЦЕССОР — главная микросхема\nМОНИТОР — устройство вывода\n"));
    }

    [Test]
    public void MergeGeneratedClues_UnknownWord_KeepsOriginalLine()
    {
        var merged = CrosswordInputParser.MergeGeneratedClues(
            "процессор",
            [new CrosswordEntry("МОНИТОР", "экран")]);

        Assert.That(merged, Is.EqualTo("процессор"));
    }

    [Test]
    public void FormatEntries_ClueWithNewline_ParseSeesBrokenLines()
    {
        var text = CrosswordInputParser.FormatEntries(
            [new CrosswordEntry("КОТ", "короткое\nопределение")]);
        var parsed = CrosswordInputParser.Parse(text);

        Assert.That(parsed.Errors, Is.Not.Empty);
        Assert.That(parsed.Errors, Does.Contain("Строка 2: нет описания — используйте формат «слово — описание»."));
    }

    [Test]
    public void FormatLayout_WritesAcrossThenDown()
    {
        var text = CrosswordInputParser.FormatLayout(SampleLayouts.CatAndCurrent());

        Assert.That(text, Is.EqualTo("КОТ — животное" + Environment.NewLine + "ТОК — электричество"));
    }

    [Test]
    public void FormatLayout_FollowsEntryOrderWhenItDiffersFromAcrossThenDown()
    {
        var text = CrosswordInputParser.FormatLayout(SampleLayouts.CatAndCurrent(SampleLayouts.TokThenKot));

        Assert.That(text, Is.EqualTo("ТОК — электричество" + Environment.NewLine + "КОТ — животное"));
    }

    [Test]
    public void FormatEntries_UsesEmDash()
    {
        var text = CrosswordInputParser.FormatEntries(
        [
            new CrosswordEntry("КОТ", "животное"),
            new CrosswordEntry("ПЕС", "друг")
        ]);

        Assert.That(text, Is.EqualTo($"КОТ — животное{Environment.NewLine}ПЕС — друг"));
    }

    private static string ToLetters(int value)
    {
        // Produce a unique alphabetic suffix without digits.
        var chars = new List<char>();
        var n = value;
        while (n > 0)
        {
            n--;
            chars.Add((char)('а' + (n % 26)));
            n /= 26;
        }

        chars.Reverse();
        return new string(chars.ToArray());
    }
}
