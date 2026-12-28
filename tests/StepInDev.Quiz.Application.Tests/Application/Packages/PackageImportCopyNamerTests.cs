using StepInDev.Quiz.Application;

namespace StepInDev.Quiz.Application.Tests.Application.Packages;

[TestFixture]
public sealed class PackageImportCopyNamerTests
{
    [Test]
    public void BuildCopyTitle_FormatsLocalDateSuffix()
    {
        var existing = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var localNow = new DateTimeOffset(2026, 12, 28, 10, 30, 0, TimeSpan.FromHours(3));

        var title = PackageImportCopyNamer.BuildCopyTitle("Цикл for", localNow, existing);

        Assert.That(title, Is.EqualTo("Цикл for (импорт 28.12)"));
        Assert.That(existing, Does.Contain("Цикл for (импорт 28.12)"));
    }

    [Test]
    public void BuildCopyTitle_BlankTitleUsesFallback()
    {
        var existing = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var localNow = new DateTimeOffset(2026, 5, 4, 9, 0, 0, TimeSpan.Zero);

        var title = PackageImportCopyNamer.BuildCopyTitle("   ", localNow, existing);

        Assert.That(title, Is.EqualTo("Без названия (импорт 04.05)"));
    }

    [Test]
    public void BuildCopyTitle_DeduplicatesCaseInsensitivelyWithinBatch()
    {
        var existing = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase)
        {
            "цикл for (импорт 28.12)"
        };
        var localNow = new DateTimeOffset(2026, 12, 28, 10, 30, 0, TimeSpan.Zero);

        var second = PackageImportCopyNamer.BuildCopyTitle("Цикл for", localNow, existing);
        var third = PackageImportCopyNamer.BuildCopyTitle("Цикл for", localNow, existing);

        Assert.That(second, Is.EqualTo("Цикл for (импорт 28.12, 2)"));
        Assert.That(third, Is.EqualTo("Цикл for (импорт 28.12, 3)"));
    }
}
