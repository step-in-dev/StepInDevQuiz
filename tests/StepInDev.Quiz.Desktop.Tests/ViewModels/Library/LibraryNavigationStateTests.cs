using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class LibraryNavigationStateTests
{
    [Test]
    public void BeginNavigation_IncrementsVersionAndInvalidatesPrior()
    {
        var state = new LibraryNavigationState();
        var first = state.BeginNavigation(LibraryTarget.CustomItem(Guid.NewGuid()));

        Assert.That(state.IsCurrent(first), Is.True);
        Assert.That(state.Version, Is.EqualTo(first));

        var second = state.BeginNavigation(LibraryTarget.Folder(Guid.NewGuid()));

        Assert.That(second, Is.EqualTo(first + 1));
        Assert.That(state.IsCurrent(first), Is.False);
        Assert.That(state.IsCurrent(second), Is.True);
        Assert.That(state.InFlightTarget, Is.EqualTo(state.ActiveTarget));
    }

    [Test]
    public void SetTarget_IncrementsVersionAndClearsInFlight()
    {
        var state = new LibraryNavigationState();
        var started = state.BeginNavigation(LibraryTarget.CustomItem(Guid.NewGuid()));
        var folder = LibraryTarget.Folder(Guid.NewGuid());

        var set = state.SetTarget(folder);

        Assert.That(set, Is.EqualTo(started + 1));
        Assert.That(state.IsCurrent(started), Is.False);
        Assert.That(state.ActiveTarget, Is.EqualTo(folder));
        Assert.That(state.InFlightTarget, Is.Null);
    }

    [Test]
    public void IsAlreadySatisfied_AlreadyOpenPaneSwitchingTarget()
    {
        var id = Guid.NewGuid();
        var target = LibraryTarget.CustomItem(id);
        var state = new LibraryNavigationState();
        state.SetTarget(target);

        Assert.That(state.IsAlreadySatisfied(target, target), Is.True);
        Assert.That(state.IsAlreadySatisfied(target, LibraryTarget.None), Is.False);
    }

    [Test]
    public void IsAlreadySatisfied_InFlightDuplicateClick()
    {
        var target = LibraryTarget.BuiltInItem("ru-warmup-01");
        var state = new LibraryNavigationState();
        state.BeginNavigation(target);

        Assert.That(state.IsAlreadySatisfied(target, LibraryTarget.None), Is.True);
    }

    [Test]
    public void IsAlreadySatisfied_NonPaneSwitchingTargets()
    {
        var folder = LibraryTarget.Folder(Guid.NewGuid());
        var group = LibraryTarget.DateGroup(LibraryDateBucket.Today);
        var state = new LibraryNavigationState();

        state.SetTarget(folder);
        Assert.That(state.IsAlreadySatisfied(folder, LibraryTarget.CustomItem(Guid.NewGuid())), Is.True);

        state.SetTarget(group);
        Assert.That(state.IsAlreadySatisfied(group, LibraryTarget.None), Is.True);

        state.SetTarget(LibraryTarget.None);
        Assert.That(state.IsAlreadySatisfied(LibraryTarget.None, LibraryTarget.None), Is.True);
    }

    [Test]
    public void CompleteNavigation_ClearsInFlightOnlyWhenVersionIsCurrent()
    {
        var state = new LibraryNavigationState();
        var first = state.BeginNavigation(LibraryTarget.CustomItem(Guid.NewGuid()));
        var secondTarget = LibraryTarget.CustomItem(Guid.NewGuid());
        var second = state.BeginNavigation(secondTarget);

        state.CompleteNavigation(first);

        Assert.That(state.InFlightTarget, Is.EqualTo(secondTarget));
        Assert.That(state.IsCurrent(second), Is.True);

        state.CompleteNavigation(second);

        Assert.That(state.InFlightTarget, Is.Null);
    }

    [Test]
    public void FromCustomNode_MapsTreeRowsToTargets()
    {
        var itemId = Guid.NewGuid();
        var folderId = Guid.NewGuid();
        var item = new QuizNodeViewModel(new Application.Quizzes.QuizLibraryEntry(
            itemId, "Дроби", DateTimeOffset.UtcNow, FolderId: null));
        var folder = new LibraryFolderNodeViewModel(folderId, "Геометрия");
        var group = new LibraryDateGroupNodeViewModel(LibraryDateBucket.Today);

        Assert.That(LibraryTarget.FromCustomNode(item), Is.EqualTo(LibraryTarget.CustomItem(itemId)));
        Assert.That(LibraryTarget.FromCustomNode(folder), Is.EqualTo(LibraryTarget.Folder(folderId)));
        Assert.That(LibraryTarget.FromCustomNode(group), Is.EqualTo(LibraryTarget.DateGroup(LibraryDateBucket.Today)));
        Assert.That(LibraryTarget.FromCustomNode(null), Is.EqualTo(LibraryTarget.None));
        Assert.That(LibraryTarget.CustomItem(itemId).SwitchesRightPane, Is.True);
        Assert.That(LibraryTarget.Folder(folderId).SwitchesRightPane, Is.False);
        Assert.That(LibraryTarget.Folder(folderId).IsCustomTreeTarget, Is.True);
        Assert.That(LibraryTarget.BuiltInItem("ru-warmup-01").IsCustomTreeTarget, Is.False);
    }
}
