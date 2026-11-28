using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal static class CrosswordFixtures
{
    public static readonly string[] TokThenKot = ["ТОК", "КОТ"];

    public static CrosswordLayout Cat() =>
        CrosswordLayout.FromPlacements(
            1,
            3,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное")]);

    public static CrosswordLayout CatAndCurrent(IReadOnlyList<string>? entryOrder = null) =>
        CrosswordLayout.FromPlacements(
            3,
            3,
            [
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                new CrosswordPlacement(2, 0, 2, CrosswordDirection.Down, "ТОК", "электричество")
            ],
            entryOrder);

    public static CrosswordDetails Details(string title, Guid? folderId = null, CrosswordLayout? layout = null)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        return new CrosswordDetails(id, title, JoinCode.Generate(), folderId, layout ?? Cat(), now, now);
    }
}
