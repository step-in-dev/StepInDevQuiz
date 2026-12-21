using System.Globalization;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizAttemptRowViewModel : ViewModelBase
{
    private readonly Func<MarkScaleContent?>? _markScale;

    public QuizAttemptRowViewModel(
        QuizAttemptSummary summary,
        Func<MarkScaleContent?>? markScale = null)
    {
        ArgumentNullException.ThrowIfNull(summary);
        Id = summary.Id;
        FullName = summary.FullName;
        Status = summary.Status;
        OpenedAt = summary.OpenedAt;
        SubmittedAt = summary.SubmittedAt;
        ProgressUpdatedAt = summary.ProgressUpdatedAt;
        Correct = summary.Correct;
        Total = summary.Total;
        FocusLossCount = summary.FocusLossCount;
        ClientIpAddress = summary.ClientIpAddress;
        ClientHostName = summary.ClientHostName;
        CurrentQuestion = summary.CurrentQuestion;
        QuestionCount = summary.QuestionCount;
        RunId = summary.RunId;
        _markScale = markScale;
    }

    public Guid Id { get; }

    public Guid RunId { get; }

    public string FullName { get; }

    public QuizAttemptStatus Status { get; }

    public DateTimeOffset OpenedAt { get; }

    public DateTimeOffset? SubmittedAt { get; }

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    public int? Correct { get; private set; }

    public int? Total { get; private set; }

    public int? FocusLossCount { get; private set; }

    public string? ClientIpAddress { get; private set; }

    public string? ClientHostName { get; private set; }

    public int? CurrentQuestion { get; private set; }

    public int? QuestionCount { get; private set; }

    /// <summary>
    /// Odd rows (1-based index 2, 4, …) get a light stripe for readability.
    /// </summary>
    [ObservableProperty]
    public partial bool IsAlternateRow { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TimeTooltipText))]
    public partial string? RunLabel { get; set; }

    [ObservableProperty]
    public partial bool ShowRunGroupHeader { get; set; }

    [ObservableProperty]
    public partial string? RunGroupHeaderText { get; set; }

    [ObservableProperty]
    public partial bool IsRunGroupActive { get; set; }

    public bool Matches(QuizAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return (Id, FullName, Status, OpenedAt, SubmittedAt, ProgressUpdatedAt,
                Correct, Total, FocusLossCount, ClientIpAddress, ClientHostName, CurrentQuestion, QuestionCount, RunId)
            == (summary.Id, summary.FullName, summary.Status, summary.OpenedAt, summary.SubmittedAt, summary.ProgressUpdatedAt,
                summary.Correct, summary.Total, summary.FocusLossCount, summary.ClientIpAddress, summary.ClientHostName, summary.CurrentQuestion, summary.QuestionCount, summary.RunId);
    }

    /// <summary>
    /// Applies a live score/focus-loss/revision update onto this row while it stays opened.
    /// Returns <see langword="false"/> when identity or status changed and the row must be replaced.
    /// </summary>
    public bool TryApplyOpenedProgress(QuizAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (!HasSameOpenedIdentity(summary))
        {
            return false;
        }

        var scoreChanged = Correct != summary.Correct
            || Total != summary.Total
            || FocusLossCount != summary.FocusLossCount;
        var revisionChanged = ProgressUpdatedAt != summary.ProgressUpdatedAt;
        var ipChanged = ClientIpAddress != summary.ClientIpAddress;
        var hostChanged = ClientHostName != summary.ClientHostName;
        var positionChanged = CurrentQuestion != summary.CurrentQuestion
            || QuestionCount != summary.QuestionCount;
        var unchanged = !scoreChanged && !revisionChanged && !ipChanged;
        if (unchanged && !hostChanged && !positionChanged)
        {
            return true;
        }

        if (scoreChanged)
        {
            Correct = summary.Correct;
            Total = summary.Total;
            FocusLossCount = summary.FocusLossCount;
            OnPropertyChanged(nameof(Correct));
            OnPropertyChanged(nameof(Total));
            OnPropertyChanged(nameof(FocusLossCount));
            OnPropertyChanged(nameof(ScoreText));
            OnPropertyChanged(nameof(Percentage));
            OnPropertyChanged(nameof(PercentageText));
            OnPropertyChanged(nameof(MarkText));
            OnPropertyChanged(nameof(FocusLossText));
            OnPropertyChanged(nameof(CanViewAnswers));
        }

        if (revisionChanged)
        {
            ProgressUpdatedAt = summary.ProgressUpdatedAt;
        }

        if (ipChanged || hostChanged)
        {
            if (ipChanged)
            {
                ClientIpAddress = summary.ClientIpAddress;
                OnPropertyChanged(nameof(ClientIpAddress));
            }

            if (hostChanged)
            {
                ClientHostName = summary.ClientHostName;
                OnPropertyChanged(nameof(ClientHostName));
            }

            OnPropertyChanged(nameof(ClientComputerText));
            OnPropertyChanged(nameof(ClientComputerTooltipText));
        }

        if (positionChanged)
        {
            CurrentQuestion = summary.CurrentQuestion;
            QuestionCount = summary.QuestionCount;
            OnPropertyChanged(nameof(CurrentQuestion));
            OnPropertyChanged(nameof(QuestionCount));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusTooltipText));
            OnPropertyChanged(nameof(HasQuestionProgress));
            OnPropertyChanged(nameof(QuestionProgressFill));
            OnPropertyChanged(nameof(QuestionProgressRemainder));
        }

        return true;
    }

    public bool IsSubmitted => Status == QuizAttemptStatus.Submitted;

    public string StatusText =>
        AttemptStatusFormat.FormatText(Status, CurrentQuestion, QuestionCount);

    public string? StatusTooltipText =>
        AttemptStatusFormat.FormatTooltip(Status, CurrentQuestion, QuestionCount);

    public bool HasQuestionProgress =>
        AttemptStatusFormat.HasQuestionProgress(Status, CurrentQuestion, QuestionCount);

    public GridLength QuestionProgressFill =>
        AttemptStatusFormat.ProgressFill(Status, CurrentQuestion, QuestionCount);

    public GridLength QuestionProgressRemainder =>
        AttemptStatusFormat.ProgressRemainder(Status, CurrentQuestion, QuestionCount);

    public string OpenedAtText =>
        OpenedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    public string SubmittedAtText =>
        SubmittedAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture)
        ?? "—";

    public string ScoreText =>
        Correct is int correct && Total is int total
            ? $"{correct} из {total}"
            : "—";

    public int? Percentage =>
        Correct is int correct && Total is int total && total > 0
            ? (int)Math.Round((double)correct / total * 100, MidpointRounding.AwayFromZero)
            : null;

    public string PercentageText =>
        Percentage is int pct ? $"{pct}%" : "—";

    public string MarkText
    {
        get
        {
            if (Percentage is not int pct || _markScale is null)
            {
                return "—";
            }

            var scale = _markScale();
            if (scale is null)
            {
                return "—";
            }

            return scale.Resolve(pct) ?? "—";
        }
    }

    public void NotifyMarkScaleChanged() => OnPropertyChanged(nameof(MarkText));

    public string FocusLossText =>
        FocusLossCount is int count
            ? count.ToString(CultureInfo.CurrentCulture)
            : "—";

    public string ClientComputerText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(ClientHostName))
            {
                return FormatShortHostName(ClientHostName);
            }

            return string.IsNullOrWhiteSpace(ClientIpAddress) ? "—" : ClientIpAddress;
        }
    }

    public string? ClientComputerTooltipText
    {
        get
        {
            var hasHost = !string.IsNullOrWhiteSpace(ClientHostName);
            var hasIp = !string.IsNullOrWhiteSpace(ClientIpAddress);
            if (hasHost && hasIp)
            {
                return $"{ClientHostName}{Environment.NewLine}{ClientIpAddress}";
            }

            if (hasHost)
            {
                return ClientHostName;
            }

            return hasIp ? ClientIpAddress : null;
        }
    }

    public string DisplayTimeText =>
        (SubmittedAt ?? OpenedAt).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    public string TimeTooltipText
    {
        get
        {
            var opened = $"Открыт: {OpenedAtText}";
            var text = SubmittedAt is null
                ? opened
                : $"{opened}{Environment.NewLine}Отправлен: {SubmittedAtText}";
            return string.IsNullOrWhiteSpace(RunLabel)
                ? text
                : $"{text}{Environment.NewLine}Группа: {RunLabel}";
        }
    }

    public bool CanViewAnswers => Correct is not null && Total is not null;

    internal QuizAttemptSummary ToSummary() =>
        new(
            Id,
            FullName,
            Status,
            OpenedAt,
            SubmittedAt,
            Correct,
            Total,
            FocusLossCount,
            ClientIpAddress,
            ProgressUpdatedAt,
            CurrentQuestion,
            QuestionCount,
            RunId,
            ClientHostName);

    private static string FormatShortHostName(string hostName)
    {
        var dot = hostName.IndexOf('.');
        return dot > 0 ? hostName[..dot] : hostName;
    }

    private bool HasSameOpenedIdentity(QuizAttemptSummary summary) =>
        (Status, summary.Status, Id, FullName, OpenedAt, SubmittedAt, RunId)
        == (QuizAttemptStatus.Opened, QuizAttemptStatus.Opened, summary.Id, summary.FullName, summary.OpenedAt, summary.SubmittedAt, summary.RunId);
}
