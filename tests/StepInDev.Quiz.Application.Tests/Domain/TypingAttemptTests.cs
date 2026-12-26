using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class TypingAttemptTests
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void TypingText_DefaultsToPracticeAndNoHints()
    {
        var text = TypingText.Create(
            "Тест",
            TypingLanguage.Ru,
            "Привет мир.",
            folderId: null,
            new StubTimeProvider(OpenedAt));

        Assert.Multiple(() =>
        {
            Assert.That(text.Mode, Is.EqualTo(TypingMode.Practice));
            Assert.That(text.AllowHints, Is.False);
        });
    }

    [Test]
    public void TypingText_InvalidMode_ThrowsExactMessage()
    {
        var text = TypingText.Create(
            "Тест",
            TypingLanguage.Ru,
            "Привет мир.",
            folderId: null,
            new StubTimeProvider(OpenedAt));
        var ex = Assert.Throws<InvalidTypingTextException>(() =>
            text.Update("Тест", TypingLanguage.Ru, "Привет мир.", OpenedAt, mode: (TypingMode)99));

        Assert.That(ex!.Message, Is.EqualTo("Некорректный режим текста."));
    }

    [Test]
    public void Open_And_SaveProgress_UpdateCharsAndClearHostNameOnIpChange()
    {
        var attempt = TypingAttempt.Open(Guid.NewGuid(), "  Иванов Иван  ", OpenedAt, totalChars: 100, clientIpAddress: "10.0.0.1");
        attempt.SetClientHostName("pc-01.local");

        attempt.SaveProgress(42, 100, OpenedAt.AddSeconds(10), "10.0.0.1");
        Assert.Multiple(() =>
        {
            Assert.That(attempt.FullName, Is.EqualTo("Иванов Иван"));
            Assert.That(attempt.TypedChars, Is.EqualTo(42));
            Assert.That(attempt.TotalChars, Is.EqualTo(100));
            Assert.That(attempt.ClientHostName, Is.EqualTo("pc-01.local"));
        });

        attempt.SaveProgress(65, 100, OpenedAt.AddSeconds(20), "10.0.0.2");
        Assert.Multiple(() =>
        {
            Assert.That(attempt.TypedChars, Is.EqualTo(65));
            Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.2"));
            Assert.That(attempt.ClientHostName, Is.Null);
        });
    }

    [Test]
    public void Submit_ComputesCanonicalCpmAccuracyAndNormalizesWeakChars()
    {
        var attempt = TypingAttempt.Open(Guid.NewGuid(), "Петрова Анна", OpenedAt, totalChars: 120);
        attempt.Submit(new TypingAttemptSubmissionData(
            ElapsedMs: 30_000,
            TotalKeystrokes: 100,
            CorrectKeystrokes: 95,
            ErrorCount: 5,
            WeakChars: [" ", "о", "о", "т", ",", "а", "б"],
            Timestamp: OpenedAt.AddSeconds(30),
            ClientIpAddress: "10.0.0.5"));

        Assert.Multiple(() =>
        {
            Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
            Assert.That(attempt.Cpm, Is.EqualTo(190));
            Assert.That(attempt.Accuracy, Is.EqualTo(95.0));
            Assert.That(attempt.WeakChars, Is.EqualTo("␣ о т , а"));
            Assert.That(attempt.TypedChars, Is.EqualTo(120));
        });

        var ex = Assert.Throws<InvalidOperationException>(() =>
            attempt.SaveProgress(10, 120, OpenedAt.AddSeconds(40)));
        Assert.That(ex!.Message, Is.EqualTo("Попытка уже отправлена."));
    }

    [Test]
    public void ComputeCpm_UnderHalfSecond_ReturnsZero()
    {
        Assert.That(TypingAttempt.ComputeCpm(20, 499), Is.EqualTo(0));
        Assert.That(TypingAttempt.ComputeCpm(int.MaxValue, 500), Is.EqualTo(int.MaxValue));
        Assert.That(TypingAttempt.ComputeAccuracy(0, 0), Is.EqualTo(100.0));
    }

    [Test]
    public void Submit_NormalizesWeakCharsRejectsControlAndNonSurrogatePairs()
    {
        var attempt = TypingAttempt.Open(Guid.NewGuid(), "Петрова Анна", OpenedAt, totalChars: 120);
        var normalized = attempt.Submit(new TypingAttemptSubmissionData(
            ElapsedMs: 10_000,
            TotalKeystrokes: 10,
            CorrectKeystrokes: 5,
            ErrorCount: 5,
            WeakChars: ["\n", "\uD800", "\u200B", "\uFEFF", "\u00AD", "\u0301", " a ", "\U000E0001", "ab", "😀", "a", "b", "c", "d", "e", "f"],
            Timestamp: OpenedAt.AddSeconds(10)));

        Assert.That(normalized, Is.EqualTo(["😀", "a", "b", "c", "d"]));
        Assert.That(attempt.WeakChars, Is.EqualTo("😀 a b c d"));

        var zeroErrors = TypingAttempt.Open(Guid.NewGuid(), "Иванов Иван", OpenedAt, totalChars: 10);
        var zeroWeak = zeroErrors.Submit(new TypingAttemptSubmissionData(
            ElapsedMs: 10_000,
            TotalKeystrokes: 10,
            CorrectKeystrokes: 10,
            ErrorCount: 0,
            WeakChars: ["о"],
            Timestamp: OpenedAt.AddSeconds(10)));
        Assert.That(zeroWeak, Is.Empty);
        Assert.That(zeroErrors.WeakChars, Is.Null);
    }

    [Test]
    public void OpenAndSubmit_EnforceBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TypingAttempt.Open(Guid.NewGuid(), "Петрова Анна", OpenedAt, totalChars: TypingLimits.MaxBodyLength + 1));

        var attempt = TypingAttempt.Open(Guid.NewGuid(), "Петрова Анна", OpenedAt, totalChars: 10);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            attempt.Submit(new TypingAttemptSubmissionData(
                ElapsedMs: 5_000,
                TotalKeystrokes: 1,
                CorrectKeystrokes: 0,
                ErrorCount: 1,
                WeakChars: null,
                Timestamp: OpenedAt.AddSeconds(5))));
    }

    [Test]
    public void TypingRun_CreateAndRename_TrimsAndClampsName()
    {
        var longName = new string('А', TypingRun.NameMaxLength + 10);
        var run = TypingRun.Create(Guid.NewGuid(), $"  {longName}  ", OpenedAt);

        Assert.That(run.Name, Has.Length.EqualTo(TypingRun.NameMaxLength));
        run.Rename("  8А  ");
        Assert.That(run.Name, Is.EqualTo("8А"));
    }
}
