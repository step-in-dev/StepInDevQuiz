using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class RussianCopyTests
{
    [TestCase(0, "попыток")]
    [TestCase(1, "попытка")]
    [TestCase(2, "попытки")]
    [TestCase(3, "попытки")]
    [TestCase(4, "попытки")]
    [TestCase(5, "попыток")]
    [TestCase(11, "попыток")]
    [TestCase(12, "попыток")]
    [TestCase(14, "попыток")]
    [TestCase(20, "попыток")]
    [TestCase(21, "попытка")]
    [TestCase(22, "попытки")]
    [TestCase(25, "попыток")]
    [TestCase(101, "попытка")]
    [TestCase(111, "попыток")]
    [TestCase(112, "попыток")]
    [TestCase(121, "попытка")]
    [TestCase(int.MinValue, "попыток")]
    public void Plural_SelectsRussianForm(int count, string expected) =>
        Assert.That(
            RussianCopy.Plural(count, "попытка", "попытки", "попыток"),
            Is.EqualTo(expected));

    [Test]
    public void Plural_AccusativeForms() =>
        Assert.That(
            RussianCopy.Plural(1, "попытку", "попытки", "попыток"),
            Is.EqualTo("попытку"));
}

[TestFixture]
public sealed class AttemptIdListTests
{
    [Test]
    public void NormalizeOrThrow_DeduplicatesIds()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var result = AttemptIdList.NormalizeOrThrow([first, second, first]);

        Assert.That(result, Is.EqualTo(new[] { first, second }));
    }

    [Test]
    public void NormalizeOrThrow_Empty_ThrowsAttemptNotFound()
    {
        var ex = Assert.Throws<QuizAttemptInvalidException>(
            () => AttemptIdList.NormalizeOrThrow([]));

        Assert.That(ex!.Message, Is.EqualTo("Попытка не найдена."));
    }

    [Test]
    public void NormalizeOrThrow_ContainsEmptyGuid_ThrowsAttemptNotFound()
    {
        var ex = Assert.Throws<QuizAttemptInvalidException>(
            () => AttemptIdList.NormalizeOrThrow([Guid.NewGuid(), Guid.Empty]));

        Assert.That(ex!.Message, Is.EqualTo("Попытка не найдена."));
    }

    [Test]
    public void NormalizeOrThrow_Null_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => AttemptIdList.NormalizeOrThrow(null!));
    }
}
