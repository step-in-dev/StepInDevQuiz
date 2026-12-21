using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptRowClientHostTests
{
    [TestCase("pc-05.school.local", "192.168.1.10", "pc-05")]
    [TestCase("CAB12-03", "192.168.1.10", "CAB12-03")]
    [TestCase(null, "192.168.1.10", "192.168.1.10")]
    [TestCase(null, null, "—")]
    public void ClientComputerText_PrefersShortHostNameThenIp(
        string? hostName,
        string? ip,
        string expected)
    {
        var row = CreateRow(hostName, ip);

        Assert.That(row.ClientComputerText, Is.EqualTo(expected));
    }

    [Test]
    public void ClientComputerTooltipText_ShowsHostAndIpWhenPresent()
    {
        var both = CreateRow("pc-05.school.local", "192.168.1.10");
        Assert.That(
            both.ClientComputerTooltipText,
            Is.EqualTo($"pc-05.school.local{Environment.NewLine}192.168.1.10"));

        var ipOnly = CreateRow(null, "192.168.1.10");
        Assert.That(ipOnly.ClientComputerTooltipText, Is.EqualTo("192.168.1.10"));

        var hostOnly = CreateRow("pc-05.school.local", null);
        Assert.That(hostOnly.ClientComputerTooltipText, Is.EqualTo("pc-05.school.local"));

        var neither = CreateRow(null, null);
        Assert.That(neither.ClientComputerTooltipText, Is.Null);
    }

    [Test]
    public void Matches_DetectsClientHostNameChangesOnSubmittedRows()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var submitted = opened.AddMinutes(5);
        var row = new QuizAttemptRowViewModel(Summary(
            id,
            QuizAttemptStatus.Submitted,
            opened,
            submitted,
            "192.168.1.10",
            "pc-05.school.local"));

        Assert.That(
            row.Matches(Summary(
                id,
                QuizAttemptStatus.Submitted,
                opened,
                submitted,
                "192.168.1.10",
                "pc-05.school.local")),
            Is.True);
        Assert.That(
            row.Matches(Summary(
                id,
                QuizAttemptStatus.Submitted,
                opened,
                submitted,
                "192.168.1.10",
                "pc-06.school.local")),
            Is.False);
    }

    [Test]
    public void TryApplyOpenedProgress_UpdatesClientHostNameInPlace()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var row = new QuizAttemptRowViewModel(Summary(
            id,
            QuizAttemptStatus.Opened,
            opened,
            submittedAt: null,
            "192.168.1.10",
            clientHostName: null));

        var changed = new List<string>();
        row.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
            {
                changed.Add(args.PropertyName);
            }
        };

        Assert.That(
            row.TryApplyOpenedProgress(Summary(
                id,
                QuizAttemptStatus.Opened,
                opened,
                submittedAt: null,
                "192.168.1.10",
                "pc-05.school.local")),
            Is.True);
        Assert.That(row.ClientHostName, Is.EqualTo("pc-05.school.local"));
        Assert.That(row.ClientComputerText, Is.EqualTo("pc-05"));
        Assert.That(changed, Does.Contain(nameof(QuizAttemptRowViewModel.ClientHostName)));
        Assert.That(changed, Does.Contain(nameof(QuizAttemptRowViewModel.ClientComputerText)));
        Assert.That(changed, Does.Contain(nameof(QuizAttemptRowViewModel.ClientComputerTooltipText)));
    }

    private static QuizAttemptRowViewModel CreateRow(string? hostName, string? ip) =>
        new(Summary(
            Guid.NewGuid(),
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(5),
            ip,
            hostName));

    private static QuizAttemptSummary Summary(
        Guid id,
        QuizAttemptStatus status,
        DateTimeOffset openedAt,
        DateTimeOffset? submittedAt,
        string? clientIpAddress,
        string? clientHostName) =>
        new(
            id,
            "Alice",
            status,
            openedAt,
            submittedAt,
            Correct: 1,
            Total: 1,
            ClientIpAddress: clientIpAddress,
            ClientHostName: clientHostName);
}
