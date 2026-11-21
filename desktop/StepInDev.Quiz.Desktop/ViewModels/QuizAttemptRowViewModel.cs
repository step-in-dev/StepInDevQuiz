using System.Globalization;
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
        _markScale = markScale;
    }

    public Guid Id { get; }

    public string FullName { get; }

    public QuizAttemptStatus Status { get; }

    public DateTimeOffset OpenedAt { get; }

    public DateTimeOffset? SubmittedAt { get; }

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    public int? Correct { get; private set; }

    public int? Total { get; private set; }

    public int? FocusLossCount { get; private set; }

    public string? ClientIpAddress { get; private set; }

    /// <summary>
    /// Odd rows (1-based index 2, 4, …) get a light stripe for readability.
    /// </summary>
    [ObservableProperty]
    public partial bool IsAlternateRow { get; set; }

    public bool Matches(QuizAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return Id == summary.Id
            && FullName == summary.FullName
            && Status == summary.Status
            && OpenedAt == summary.OpenedAt
            && SubmittedAt == summary.SubmittedAt
            && ProgressUpdatedAt == summary.ProgressUpdatedAt
            && Correct == summary.Correct
            && Total == summary.Total
            && FocusLossCount == summary.FocusLossCount
            && ClientIpAddress == summary.ClientIpAddress;
    }

    /// <summary>
    /// Applies a live score/focus-loss/revision update onto this row while it stays opened.
    /// Returns <see langword="false"/> when identity or status changed and the row must be replaced.
    /// </summary>
    public bool TryApplyOpenedProgress(QuizAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (Status != QuizAttemptStatus.Opened
            || summary.Status != QuizAttemptStatus.Opened
            || Id != summary.Id
            || FullName != summary.FullName
            || OpenedAt != summary.OpenedAt
            || SubmittedAt != summary.SubmittedAt)
        {
            return false;
        }

        var scoreChanged = Correct != summary.Correct
            || Total != summary.Total
            || FocusLossCount != summary.FocusLossCount;
        var revisionChanged = ProgressUpdatedAt != summary.ProgressUpdatedAt;
        var ipChanged = ClientIpAddress != summary.ClientIpAddress;
        if (!scoreChanged && !revisionChanged && !ipChanged)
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

        if (ipChanged)
        {
            ClientIpAddress = summary.ClientIpAddress;
            OnPropertyChanged(nameof(ClientIpAddress));
            OnPropertyChanged(nameof(ClientIpText));
        }

        return true;
    }

    public bool IsSubmitted => Status == QuizAttemptStatus.Submitted;

    public string StatusText =>
        IsSubmitted
            ? "Завершено"
            : "В процессе";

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

    public string ClientIpText =>
        string.IsNullOrWhiteSpace(ClientIpAddress) ? "—" : ClientIpAddress;

    public string DisplayTimeText =>
        (SubmittedAt ?? OpenedAt).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    public string TimeTooltipText
    {
        get
        {
            var opened = $"Открыт: {OpenedAtText}";
            return SubmittedAt is null
                ? opened
                : $"{opened}{Environment.NewLine}Отправлен: {SubmittedAtText}";
        }
    }

    public bool CanViewAnswers => Correct is not null && Total is not null;
}
