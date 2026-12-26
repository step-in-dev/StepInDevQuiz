using System.Globalization;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingAttemptRowViewModel : ViewModelBase, IAttemptRowItem
{
    public TypingAttemptRowViewModel(TypingAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        Id = summary.Id;
        RunId = summary.RunId;
        FullName = summary.FullName;
        Status = summary.Status;
        OpenedAt = summary.OpenedAt;
        SubmittedAt = summary.SubmittedAt;
        ProgressUpdatedAt = summary.ProgressUpdatedAt;
        TypedChars = summary.TypedChars;
        TotalChars = summary.TotalChars;
        ElapsedMs = summary.ElapsedMs;
        ErrorCount = summary.ErrorCount;
        Cpm = summary.Cpm;
        Accuracy = summary.Accuracy;
        WeakChars = summary.WeakChars;
        ClientIpAddress = summary.ClientIpAddress;
        ClientHostName = summary.ClientHostName;
    }

    public Guid Id { get; }

    public Guid RunId { get; }

    public string FullName { get; }

    public QuizAttemptStatus Status { get; }

    public DateTimeOffset OpenedAt { get; }

    public DateTimeOffset? SubmittedAt { get; }

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    public int? TypedChars { get; private set; }

    public int? TotalChars { get; private set; }

    public int? ElapsedMs { get; }

    public int? ErrorCount { get; }

    public int? Cpm { get; }

    public double? Accuracy { get; }

    public string? WeakChars { get; }

    public string? ClientIpAddress { get; private set; }

    public string? ClientHostName { get; private set; }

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

    public bool IsSubmitted => Status == QuizAttemptStatus.Submitted;

    public string StatusText =>
        AttemptStatusFormat.FormatTypingStatusText(Status, TypedChars, TotalChars);

    public string? StatusTooltipText =>
        AttemptStatusFormat.FormatTypingStatusTooltip(Status, TypedChars, TotalChars);

    public bool HasTypingProgress =>
        AttemptStatusFormat.HasTypingProgress(Status, TypedChars, TotalChars);

    public GridLength TypingProgressFill =>
        AttemptStatusFormat.TypingProgressFill(Status, TypedChars, TotalChars);

    public GridLength TypingProgressRemainder =>
        AttemptStatusFormat.TypingProgressRemainder(Status, TypedChars, TotalChars);

    public string SpeedText =>
        Cpm is int cpm ? string.Create(CultureInfo.CurrentCulture, $"{cpm} зн/мин") : "—";

    public string AccuracyText =>
        Accuracy is double acc ? string.Create(CultureInfo.CurrentCulture, $"{acc:0.#}%") : "—";

    public string ErrorsText =>
        ErrorCount is int errors ? errors.ToString(CultureInfo.CurrentCulture) : "—";

    public string? ErrorsTooltipText =>
        string.IsNullOrWhiteSpace(WeakChars) ? null : $"Чаще ошибались: {WeakChars}";

    public string DurationText => AttemptStatusFormat.FormatElapsed(ElapsedMs);

    public string ClientComputerText =>
        AttemptStatusFormat.FormatClientComputer(ClientHostName, ClientIpAddress);

    public string? ClientComputerTooltipText =>
        AttemptStatusFormat.FormatClientComputerTooltip(ClientHostName, ClientIpAddress);

    public string DisplayTimeText =>
        SubmittedAt is DateTimeOffset finished
            ? AttemptStatusFormat.FormatTimestamp(finished)
            : "—";

    public string TimeTooltipText =>
        AttemptStatusFormat.FormatTimeTooltip(OpenedAt, SubmittedAt, RunLabel, "Завершено");

    public bool Matches(TypingAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return (Id, FullName, Status, OpenedAt, SubmittedAt, ProgressUpdatedAt,
                TypedChars, TotalChars, ElapsedMs, ErrorCount, Cpm, Accuracy, WeakChars,
                ClientIpAddress, ClientHostName, RunId)
            == (summary.Id, summary.FullName, summary.Status, summary.OpenedAt, summary.SubmittedAt, summary.ProgressUpdatedAt,
                summary.TypedChars, summary.TotalChars, summary.ElapsedMs, summary.ErrorCount, summary.Cpm, summary.Accuracy, summary.WeakChars,
                summary.ClientIpAddress, summary.ClientHostName, summary.RunId);
    }

    public bool TryApplyOpenedProgress(TypingAttemptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if ((Status, summary.Status, Id, FullName, OpenedAt, SubmittedAt, RunId)
            != (QuizAttemptStatus.Opened, QuizAttemptStatus.Opened, summary.Id, summary.FullName, summary.OpenedAt, summary.SubmittedAt, summary.RunId))
        {
            return false;
        }

        var progressChanged = TypedChars != summary.TypedChars
            || TotalChars != summary.TotalChars;
        var revisionChanged = ProgressUpdatedAt != summary.ProgressUpdatedAt;
        var ipChanged = ClientIpAddress != summary.ClientIpAddress;
        var hostChanged = ClientHostName != summary.ClientHostName;
        if (!progressChanged && !revisionChanged && !ipChanged && !hostChanged)
        {
            return true;
        }

        if (progressChanged)
        {
            TypedChars = summary.TypedChars;
            TotalChars = summary.TotalChars;
            OnPropertyChanged(nameof(TypedChars));
            OnPropertyChanged(nameof(TotalChars));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusTooltipText));
            OnPropertyChanged(nameof(HasTypingProgress));
            OnPropertyChanged(nameof(TypingProgressFill));
            OnPropertyChanged(nameof(TypingProgressRemainder));
        }

        if (revisionChanged)
        {
            ProgressUpdatedAt = summary.ProgressUpdatedAt;
        }

        if (ipChanged || hostChanged)
        {
            ClientIpAddress = summary.ClientIpAddress;
            ClientHostName = summary.ClientHostName;
            if (ipChanged)
            {
                OnPropertyChanged(nameof(ClientIpAddress));
            }

            if (hostChanged)
            {
                OnPropertyChanged(nameof(ClientHostName));
            }

            OnPropertyChanged(nameof(ClientComputerText));
            OnPropertyChanged(nameof(ClientComputerTooltipText));
        }

        return true;
    }
}
