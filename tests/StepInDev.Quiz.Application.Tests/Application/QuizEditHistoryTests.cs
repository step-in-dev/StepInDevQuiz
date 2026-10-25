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
        var tip = Content("A");
        var history = new QuizEditHistory(tip);
        var next = Content("B");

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
        var tip = Content("A");
        var history = new QuizEditHistory(tip);

        Assert.That(history.TryPushCheckpoint(Content("A")), Is.False);
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void TryUndo_RestoresPreviousAndEnablesRedo()
    {
        var history = new QuizEditHistory(Content("A"));
        history.TryPushCheckpoint(Content("B"));

        var restored = history.TryUndo(Content("B"));

        Assert.That(restored!.Title, Is.EqualTo("A"));
        Assert.That(history.Tip.Title, Is.EqualTo("A"));
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.True);
    }

    [Test]
    public void TryRedo_RestoresNextAndEnablesUndo()
    {
        var history = new QuizEditHistory(Content("A"));
        history.TryPushCheckpoint(Content("B"));
        history.TryUndo(Content("B"));

        var restored = history.TryRedo(Content("A"));

        Assert.That(restored!.Title, Is.EqualTo("B"));
        Assert.That(history.Tip.Title, Is.EqualTo("B"));
        Assert.That(history.CanUndo, Is.True);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void TryPushCheckpoint_AfterUndo_ClearsRedo()
    {
        var history = new QuizEditHistory(Content("A"));
        history.TryPushCheckpoint(Content("B"));
        history.TryUndo(Content("B"));

        Assert.That(history.CanRedo, Is.True);

        history.TryPushCheckpoint(Content("C"));

        Assert.That(history.CanRedo, Is.False);
        Assert.That(history.TryRedo(Content("C")), Is.Null);
        Assert.That(history.Tip.Title, Is.EqualTo("C"));
    }

    [Test]
    public void TryPushCheckpoint_BeyondCap_DropsOldest()
    {
        var history = new QuizEditHistory(Content("0"));
        for (var i = 1; i <= QuizEditHistory.MaxStackDepth + 1; i++)
        {
            history.TryPushCheckpoint(Content(i.ToString(CultureInfo.InvariantCulture)));
        }

        var titles = new List<string>();
        var current = Content((QuizEditHistory.MaxStackDepth + 1).ToString(CultureInfo.InvariantCulture));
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
        var history = new QuizEditHistory(Content("A"));
        Assert.That(history.TryUndo(Content("A")), Is.Null);
        Assert.That(history.CanUndo, Is.False);
    }

    [Test]
    public void TryRedo_WhenEmpty_ReturnsNull()
    {
        var history = new QuizEditHistory(Content("A"));
        Assert.That(history.TryRedo(Content("A")), Is.Null);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void ResetTo_ClearsStacksAndSetsTip()
    {
        var history = new QuizEditHistory(Content("A"));
        history.TryPushCheckpoint(Content("B"));
        history.TryUndo(Content("B"));

        history.ResetTo(Content("Z"));

        Assert.That(history.Tip.Title, Is.EqualTo("Z"));
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.False);
    }

    [Test]
    public void SameEditableContent_IgnoresTimestamps()
    {
        var left = Content("A", CreatedAt);
        var right = Content("A", CreatedAt.AddHours(1));

        Assert.That(QuizEditHistory.SameEditableContent(left, right), Is.True);
    }

    [Test]
    public void SameEditableContent_IgnoresTakingSettings()
    {
        var left = Content("A") with
        {
            OverrideTakingSettings = false,
            CollectStudentInfo = true,
            TimeLimitMinutes = 10,
        };
        var right = Content("A") with
        {
            OverrideTakingSettings = true,
            CollectStudentInfo = false,
            TimeLimitMinutes = 20,
        };

        Assert.That(QuizEditHistory.SameEditableContent(left, right), Is.True);
    }

    [Test]
    public void TryPushCheckpoint_WhenOnlyTakingSettingsDiffer_IsNoOp()
    {
        var tip = Content("A") with
        {
            OverrideTakingSettings = false,
            CollectStudentInfo = true,
            TimeLimitMinutes = 10,
        };
        var history = new QuizEditHistory(tip);
        var next = Content("A") with
        {
            OverrideTakingSettings = true,
            CollectStudentInfo = false,
            TimeLimitMinutes = 45,
        };

        Assert.That(history.TryPushCheckpoint(next), Is.False);
        Assert.That(history.CanUndo, Is.False);
        Assert.That(history.CanRedo, Is.False);
    }

    private static QuizContent Content(string title, DateTimeOffset? updatedAt = null)
    {
        var stamp = updatedAt ?? CreatedAt;
        return new QuizContent(QuizId, title, "AAAA2B", CreatedAt, stamp, []);
    }
}
