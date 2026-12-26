using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class UiPreferencesTests
{
    [Test]
    public void Empty_UsesDefaultPort()
    {
        Assert.That(UiPreferences.Empty.Port, Is.EqualTo(UiPreferences.DefaultPort));
        Assert.That(UiPreferences.DefaultPort, Is.EqualTo(38471));
    }

    [Test]
    public void Empty_UsesDefaultStartWebServerOnLaunch()
    {
        Assert.That(UiPreferences.Empty.StartWebServerOnLaunch, Is.True);
        Assert.That(UiPreferences.DefaultStartWebServerOnLaunch, Is.True);
    }

    [Test]
    public void Normalized_KeepsStartWebServerOnLaunch()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            UiPreferences.DefaultPort,
            StartWebServerOnLaunch: false).Normalized();

        Assert.That(normalized.StartWebServerOnLaunch, Is.False);
    }

    [Test]
    public void Normalized_KeepsValidPort()
    {
        var normalized = new UiPreferences(UiPreferences.DefaultTreePaneWidth, 12345).Normalized();

        Assert.That(normalized.Port, Is.EqualTo(12345));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(65536)]
    public void Normalized_InvalidPort_FallsBackToDefault(int port)
    {
        var normalized = new UiPreferences(UiPreferences.DefaultTreePaneWidth, port).Normalized();

        Assert.That(normalized.Port, Is.EqualTo(UiPreferences.DefaultPort));
    }

    [Test]
    public void Empty_LeavesWindowGeometryUnset()
    {
        Assert.That(UiPreferences.Empty.WindowX, Is.Null);
        Assert.That(UiPreferences.Empty.WindowY, Is.Null);
        Assert.That(UiPreferences.Empty.WindowWidth, Is.Null);
        Assert.That(UiPreferences.Empty.WindowHeight, Is.Null);
        Assert.That(UiPreferences.Empty.WindowMaximized, Is.False);
    }

    [Test]
    public void Normalized_KeepsNullWindowGeometry()
    {
        var normalized = UiPreferences.Empty.Normalized();

        Assert.That(normalized.WindowX, Is.Null);
        Assert.That(normalized.WindowY, Is.Null);
        Assert.That(normalized.WindowWidth, Is.Null);
        Assert.That(normalized.WindowHeight, Is.Null);
    }

    [Test]
    public void Normalized_ClampsWindowSize()
    {
        var tooSmall = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowWidth: 10,
            WindowHeight: 20).Normalized();
        var tooLarge = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowWidth: 50000,
            WindowHeight: 50000).Normalized();

        Assert.That(tooSmall.WindowWidth, Is.EqualTo(UiPreferences.MinWindowWidth));
        Assert.That(tooSmall.WindowHeight, Is.EqualTo(UiPreferences.MinWindowHeight));
        Assert.That(tooLarge.WindowWidth, Is.EqualTo(UiPreferences.MaxWindowWidth));
        Assert.That(tooLarge.WindowHeight, Is.EqualTo(UiPreferences.MaxWindowHeight));
    }

    [Test]
    public void Normalized_InvalidWindowSize_ClearsToNull()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowWidth: double.NaN,
            WindowHeight: double.NegativeInfinity).Normalized();

        Assert.That(normalized.WindowWidth, Is.Null);
        Assert.That(normalized.WindowHeight, Is.Null);
    }

    [Test]
    public void Normalized_KeepsWindowMaximized()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowMaximized: true).Normalized();

        Assert.That(normalized.WindowMaximized, Is.True);
    }

    [Test]
    public void Normalized_InvalidCoordinates_ClearToNull()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowX: double.NaN,
            WindowY: double.PositiveInfinity).Normalized();

        Assert.That(normalized.WindowX, Is.Null);
        Assert.That(normalized.WindowY, Is.Null);
    }

    [Test]
    public void Empty_UsesDefaultAttemptsNameColumnWidth()
    {
        Assert.That(
            UiPreferences.Empty.AttemptsNameColumnWidth,
            Is.EqualTo(UiPreferences.DefaultAttemptsNameColumnWidth));
        Assert.That(UiPreferences.DefaultAttemptsNameColumnWidth, Is.EqualTo(200));
    }

    [Test]
    public void Normalized_ClampsAttemptsNameColumnWidth()
    {
        var tooSmall = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            AttemptsNameColumnWidth: 10).Normalized();
        var tooLarge = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            AttemptsNameColumnWidth: 5000).Normalized();

        Assert.That(tooSmall.AttemptsNameColumnWidth, Is.EqualTo(UiPreferences.MinAttemptsNameColumnWidth));
        Assert.That(tooLarge.AttemptsNameColumnWidth, Is.EqualTo(UiPreferences.MaxAttemptsNameColumnWidth));
    }

    [Test]
    public void Normalized_InvalidAttemptsNameColumnWidth_FallsBackToDefault()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            AttemptsNameColumnWidth: double.NaN).Normalized();

        Assert.That(
            normalized.AttemptsNameColumnWidth,
            Is.EqualTo(UiPreferences.DefaultAttemptsNameColumnWidth));
    }

    [Test]
    public void Empty_UsesSharedEmptyCollapsedFolderLists()
    {
        Assert.That(UiPreferences.Empty.QuizCollapsedFolderIds, Is.Empty);
        Assert.That(UiPreferences.Empty.CrosswordCollapsedFolderIds, Is.Empty);
        Assert.That(
            UiPreferences.Empty.Normalized().QuizCollapsedFolderIds,
            Is.SameAs(UiPreferences.Empty.QuizCollapsedFolderIds));
        Assert.That(
            UiPreferences.Empty.Normalized().CrosswordCollapsedFolderIds,
            Is.SameAs(UiPreferences.Empty.CrosswordCollapsedFolderIds));
    }

    [Test]
    public void Normalized_FolderIds_NullEmptyAndInvalidBecomeSharedEmpty()
    {
        var fromNull = new UiPreferences(UiPreferences.DefaultTreePaneWidth).Normalized();
        var fromEmpty = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            QuizCollapsedFolderIds: [],
            CrosswordCollapsedFolderIds: []).Normalized();
        var fromInvalid = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            QuizCollapsedFolderIds: [Guid.Empty, Guid.Empty],
            CrosswordCollapsedFolderIds: [Guid.Empty]).Normalized();

        Assert.That(fromNull.QuizCollapsedFolderIds, Is.SameAs(fromEmpty.QuizCollapsedFolderIds));
        Assert.That(fromNull.CrosswordCollapsedFolderIds, Is.SameAs(fromEmpty.CrosswordCollapsedFolderIds));
        Assert.That(fromInvalid.QuizCollapsedFolderIds, Is.SameAs(fromEmpty.QuizCollapsedFolderIds));
        Assert.That(fromInvalid.CrosswordCollapsedFolderIds, Is.SameAs(fromEmpty.CrosswordCollapsedFolderIds));
        Assert.That(fromNull, Is.EqualTo(UiPreferences.Empty));
        Assert.That(fromEmpty, Is.EqualTo(UiPreferences.Empty));
        Assert.That(fromInvalid, Is.EqualTo(UiPreferences.Empty));
    }

    [Test]
    public void Normalized_FolderIds_DropsEmptyAndDuplicatesAndKeepsOtherFields()
    {
        var first = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var second = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            Port: 12345,
            StartWebServerOnLaunch: false,
            WindowX: 40,
            AttemptsNameColumnWidth: 260,
            QuizCollapsedFolderIds: [Guid.Empty, first, first, second],
            CrosswordCollapsedFolderIds: [second, Guid.Empty, second]).Normalized();

        Assert.That(normalized.QuizCollapsedFolderIds, Is.EqualTo(new[] { first, second }));
        Assert.That(normalized.CrosswordCollapsedFolderIds, Is.EqualTo(new[] { second }));
        Assert.That(normalized.Port, Is.EqualTo(12345));
        Assert.That(normalized.StartWebServerOnLaunch, Is.False);
        Assert.That(normalized.WindowX, Is.EqualTo(40));
        Assert.That(normalized.AttemptsNameColumnWidth, Is.EqualTo(260));
    }

    [Test]
    public void Equals_FolderIds_BySequenceNotReference()
    {
        var id = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var left = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            QuizCollapsedFolderIds: [id],
            CrosswordCollapsedFolderIds: [id]).Normalized();
        var right = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            QuizCollapsedFolderIds: [id],
            CrosswordCollapsedFolderIds: [id]).Normalized();

        Assert.That(left, Is.EqualTo(right));
        Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
        Assert.That(ReferenceEquals(left.QuizCollapsedFolderIds, right.QuizCollapsedFolderIds), Is.False);
    }

    [Test]
    public void Normalized_SortOrders_KeepsValidAndRejectsLastAttemptForCrosswords()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            QuizSortOrder: LibrarySortOrder.LastAttemptNewest,
            CrosswordSortOrder: LibrarySortOrder.LastAttemptNewest).Normalized();

        Assert.That(normalized.QuizSortOrder, Is.EqualTo(LibrarySortOrder.LastAttemptNewest));
        Assert.That(normalized.CrosswordSortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That(
            new UiPreferences(UiPreferences.DefaultTreePaneWidth, CrosswordSortOrder: LibrarySortOrder.UpdatedNewest)
                .Normalized().CrosswordSortOrder,
            Is.EqualTo(LibrarySortOrder.UpdatedNewest));
    }

    [Test]
    public void Normalized_UndefinedSortOrder_FallsBackToTitle()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            QuizSortOrder: (LibrarySortOrder)42,
            CrosswordSortOrder: (LibrarySortOrder)(-1)).Normalized();

        Assert.That(normalized.QuizSortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That(normalized.CrosswordSortOrder, Is.EqualTo(LibrarySortOrder.Title));
    }

    [Test]
    public void Equals_IncludesSortOrders()
    {
        var baseline = UiPreferences.Empty;
        var quizSorted = baseline with { QuizSortOrder = LibrarySortOrder.UpdatedNewest };
        var crosswordSorted = baseline with { CrosswordSortOrder = LibrarySortOrder.UpdatedNewest };

        Assert.That(quizSorted, Is.Not.EqualTo(baseline));
        Assert.That(crosswordSorted, Is.Not.EqualTo(baseline));
        Assert.That(quizSorted, Is.EqualTo(baseline with { QuizSortOrder = LibrarySortOrder.UpdatedNewest }));
        Assert.That(
            quizSorted.GetHashCode(),
            Is.EqualTo((baseline with { QuizSortOrder = LibrarySortOrder.UpdatedNewest }).GetHashCode()));
    }

    [Test]
    public void Empty_UsesTypingDefaults()
    {
        Assert.That(UiPreferences.Empty.TypingCollapsedFolderIds, Is.Empty);
        Assert.That(UiPreferences.Empty.TypingSortOrder, Is.EqualTo(LibrarySortOrder.Title));
    }

    [Test]
    public void Normalized_TypingSortOrder_AllowsLastAttemptAndRejectsUnknown()
    {
        Assert.That(
            new UiPreferences(UiPreferences.DefaultTreePaneWidth, TypingSortOrder: LibrarySortOrder.LastAttemptNewest)
                .Normalized().TypingSortOrder,
            Is.EqualTo(LibrarySortOrder.LastAttemptNewest));
        Assert.That(
            new UiPreferences(UiPreferences.DefaultTreePaneWidth, TypingSortOrder: LibrarySortOrder.UpdatedNewest)
                .Normalized().TypingSortOrder,
            Is.EqualTo(LibrarySortOrder.UpdatedNewest));
        Assert.That(
            new UiPreferences(UiPreferences.DefaultTreePaneWidth, TypingSortOrder: (LibrarySortOrder)42)
                .Normalized().TypingSortOrder,
            Is.EqualTo(LibrarySortOrder.Title));
    }

    [Test]
    public void Normalized_TypingCollapsedFolderIds_DropEmptyAndDuplicates()
    {
        var first = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            TypingCollapsedFolderIds: [Guid.Empty, first, first]).Normalized();

        Assert.That(normalized.TypingCollapsedFolderIds, Is.EqualTo(new[] { first }));
        Assert.That(
            new UiPreferences(UiPreferences.DefaultTreePaneWidth, TypingCollapsedFolderIds: [first])
                .Normalized(),
            Is.Not.EqualTo(UiPreferences.Empty));
    }
}
