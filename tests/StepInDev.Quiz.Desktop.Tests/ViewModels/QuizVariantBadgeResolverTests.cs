using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizVariantBadgeResolverTests
{
    private const string BaseTitle = "Циклы и ветвления в Python (8 класс)";

    [Test]
    public void Apply_ExplicitVariants_StripSuffixIntoBadge()
    {
        var v2 = Node(BaseTitle + " — вариант 2");
        var v3 = Node(BaseTitle + " — вариант 3");

        QuizVariantBadgeResolver.Apply([v2, v3]);

        Assert.That(v2.TreeTitle, Is.EqualTo(BaseTitle));
        Assert.That(v2.VariantBadgeText, Is.EqualTo("В2"));
        Assert.That(v3.VariantBadgeText, Is.EqualTo("В3"));
        Assert.That(v2.DisplayTitle, Is.EqualTo(BaseTitle + " — вариант 2"), "Full title stays for dialogs and exports.");
    }

    [Test]
    public void Apply_BaseWithSiblingVariant_InfersFirstVariant()
    {
        var folderId = Guid.NewGuid();
        var baseQuiz = Node(BaseTitle, folderId);
        var variant = Node(BaseTitle + " — вариант 2", folderId);
        var unrelated = Node("Другой тест", folderId);

        QuizVariantBadgeResolver.Apply([baseQuiz, variant, unrelated]);

        Assert.That(baseQuiz.VariantBadgeText, Is.EqualTo("В1"));
        Assert.That(baseQuiz.HasVariantBadge, Is.True);
        Assert.That(baseQuiz.TreeTitle, Is.EqualTo(BaseTitle));
        Assert.That(unrelated.HasVariantBadge, Is.False);
    }

    [Test]
    public void Apply_VariantInAnotherFolder_DoesNotMarkBase()
    {
        var baseQuiz = Node(BaseTitle, folderId: null);
        var variant = Node(BaseTitle + " — вариант 2", Guid.NewGuid());

        QuizVariantBadgeResolver.Apply([baseQuiz, variant]);

        Assert.That(baseQuiz.HasVariantBadge, Is.False);
        Assert.That(variant.VariantBadgeText, Is.EqualTo("В2"));
    }

    [Test]
    public void Apply_IgnoresCaseWhenMatchingBase()
    {
        var baseQuiz = Node("дроби");
        var variant = Node("Дроби — вариант 2");

        QuizVariantBadgeResolver.Apply([baseQuiz, variant]);

        Assert.That(baseQuiz.VariantBadgeText, Is.EqualTo("В1"));
    }

    [Test]
    public void Apply_AfterVariantRenamed_RemovesInferredFirstVariant()
    {
        var baseQuiz = Node(BaseTitle);
        var variant = Node(BaseTitle + " — вариант 2");
        QuizVariantBadgeResolver.Apply([baseQuiz, variant]);

        variant.UpdateTitle("Самостоятельная работа");
        QuizVariantBadgeResolver.Apply([baseQuiz, variant]);

        Assert.That(baseQuiz.HasVariantBadge, Is.False);
        Assert.That(variant.HasVariantBadge, Is.False);
        Assert.That(variant.TreeTitle, Is.EqualTo("Самостоятельная работа"));
    }

    private static QuizNodeViewModel Node(string title, Guid? folderId = null) =>
        new(new QuizLibraryEntry(Guid.NewGuid(), title, DateTimeOffset.UtcNow, folderId));
}
