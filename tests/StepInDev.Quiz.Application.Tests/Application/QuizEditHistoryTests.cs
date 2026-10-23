using System.Globalization;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizEditHistoryTests
{
    private static readonly Guid QuizId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public void TryPushCheckpoint_WhenContentDiffers_PushesTipAndClearsRedo()
    {
        var tip = Draft("A");
        var history = new QuizEditHistory(tip);
        var next = Draft("B");

        Assert.That(history.TryPushCheckpoint(next), Is.True);
        Assert.That(history.Tip.Title, Is.EqualTo("B"));
        Assert.That(history.CanUndo, Is.True);
        Assert.That(history.CanRedo, Is.False);

        var undone = history.TryUndo(next);
        Assert.That(undone!.Title, Is.EqualTo("A"));
    }

    [Test]
    public void TryPushCheckpoint_WhenContentSame_IsNoOp()
    {
        var tip = Draft("A");
        var history = new QuizEditHistory(tip);

        Assert.That(history.TryPushCheckpoint(Draft("A")), Is.False);
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void TryUndo_RestoresPreviousAndEnablesRedo()
    {
        var history = new QuizEditHistory(Draft("A"));
        history.TryPushCheckpoint(Draft("B"));

        var restored = history.TryUndo(Draft("B"));

        Assert.That(restored!.Title, Is.EqualTo("A"));
        Assert.That(history.Tip.Title, Is.EqualTo("A"));
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.True);
    }

    [Test]
    public void TryRedo_RestoresNextAndEnablesUndo()
    {
        var history = new QuizEditHistory(Draft("A"));
        history.TryPushCheckpoint(Draft("B"));
        history.TryUndo(Draft("B"));

        var restored = history.TryRedo(Draft("A"));

        Assert.That(restored!.Title, Is.EqualTo("B"));
        Assert.That(history.Tip.Title, Is.EqualTo("B"));
        Assert.That(history.CanUndo, Is.True);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void TryPushCheckpoint_AfterUndo_ClearsRedo()
    {
        var history = new QuizEditHistory(Draft("A"));
        history.TryPushCheckpoint(Draft("B"));
        history.TryUndo(Draft("B"));

        Assert.That(history.CanRedo, Is.True);

        history.TryPushCheckpoint(Draft("C"));

        Assert.That(history.CanRedo, Is.False);
        Assert.That(history.TryRedo(Draft("C")), Is.Null);
        Assert.That(history.Tip.Title, Is.EqualTo("C"));
    }

    [Test]
    public void TryPushCheckpoint_BeyondCap_DropsOldest()
    {
        var history = new QuizEditHistory(Draft("0"));
        for (var i = 1; i <= QuizEditHistory.MaxStackDepth + 1; i++)
        {
            history.TryPushCheckpoint(Draft(i.ToString(CultureInfo.InvariantCulture)));
        }

        var titles = new List<string>();
        var current = Draft((QuizEditHistory.MaxStackDepth + 1).ToString(CultureInfo.InvariantCulture));
        while (history.CanUndo)
        {
            var previous = history.TryUndo(current);
            Assert.That(previous, Is.Not.Null);
            titles.Add(previous!.Title);
            current = previous;
        }

        Assert.That(titles, Has.Count.EqualTo(QuizEditHistory.MaxStackDepth));
        Assert.That(titles[^1], Is.EqualTo("1"));
        Assert.That(titles, Does.Not.Contain("0"));
    }

    [Test]
    public void TryUndo_WhenEmpty_ReturnsNull()
    {
        var history = new QuizEditHistory(Draft("A"));
        Assert.That(history.TryUndo(Draft("A")), Is.Null);
        Assert.That(history.CanUndo, Is.False);
    }

    [Test]
    public void TryRedo_WhenEmpty_ReturnsNull()
    {
        var history = new QuizEditHistory(Draft("A"));
        Assert.That(history.TryRedo(Draft("A")), Is.Null);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void ResetTo_ClearsStacksAndSetsTip()
    {
        var history = new QuizEditHistory(Draft("A"));
        history.TryPushCheckpoint(Draft("B"));
        history.TryUndo(Draft("B"));

        history.ResetTo(Draft("Z"));

        Assert.That(history.Tip.Title, Is.EqualTo("Z"));
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void SameContent_IgnoresTimestamps()
    {
        var left = Draft("A", CreatedAt);
        var right = Draft("A", CreatedAt.AddHours(1));

        Assert.That(QuizEditHistory.SameContent(left, right), Is.True);
    }

    [Test]
    public void SameContent_IgnoresTakingSettings()
    {
        var left = Draft("A") with
        {
            OverrideTakingSettings = false,
            CollectStudentInfo = true,
            TimeLimitMinutes = 10,
        };
        var right = Draft("A") with
        {
            OverrideTakingSettings = true,
            CollectStudentInfo = false,
            TimeLimitMinutes = 20,
        };

        Assert.That(QuizEditHistory.SameContent(left, right), Is.True);
    }

    [Test]
    public void TryPushCheckpoint_WhenOnlyTakingSettingsDiffer_IsNoOp()
    {
        var tip = Draft("A") with
        {
            OverrideTakingSettings = false,
            CollectStudentInfo = true,
            TimeLimitMinutes = 10,
        };
        var history = new QuizEditHistory(tip);
        var next = Draft("A") with
        {
            OverrideTakingSettings = true,
            CollectStudentInfo = false,
            TimeLimitMinutes = 45,
        };

        Assert.That(history.TryPushCheckpoint(next), Is.False);
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.False);
    }

    private static QuizDraft Draft(string title, DateTimeOffset? updatedAt = null)
    {
        var stamp = updatedAt ?? CreatedAt;
        return new QuizDraft(QuizId, title, "AAAA2B", CreatedAt, stamp, []);
    }
}
