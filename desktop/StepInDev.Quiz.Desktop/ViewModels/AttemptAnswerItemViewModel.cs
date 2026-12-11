using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record AttemptAnswerActions(
    Guid QuizId,
    Func<Guid, Guid, int?, CancellationToken, Task<QuizAttemptRegradeResult>> OverrideGrade,
    Func<Guid, Guid, string, CancellationToken, Task<AcceptOpenTextKeyResult>> AcceptKey,
    Func<Guid, string, bool>? MergeIntoEditor,
    Action? AfterRegrade);

public sealed record AttemptAnswerCommands(
    Guid QuizId,
    Guid AttemptId,
    Func<Guid, Guid, int?, CancellationToken, Task<QuizAttemptRegradeResult>> OverrideGrade,
    Func<Guid, Guid, string, CancellationToken, Task<AcceptOpenTextKeyResult>> AcceptKey,
    Func<Guid, int, Task> ReloadAfterOverride,
    Func<Task> ReloadAfterPromote,
    Func<Guid, string, bool>? MergeIntoEditor,
    Action<Guid>? DismissPromote,
    Action<string> ReportError);

public sealed partial class AttemptAnswerItemViewModel : ViewModelBase
{
    private readonly AttemptAnswerReviewItem _item;
    private readonly AttemptAnswerCommands? _commands;
    private readonly bool _attemptSubmitted;

    public AttemptAnswerItemViewModel(
        AttemptAnswerReviewItem item,
        bool attemptSubmitted,
        AttemptAnswerCommands? commands = null,
        Bitmap? imagePreview = null)
    {
        _item = item;
        _attemptSubmitted = attemptSubmitted;
        _commands = commands;
        ImagePreview = imagePreview;
        PointOptions = Enumerable.Range(0, Math.Max(item.TotalPoints, 0) + 1).ToList();
        SelectedPoints = item.EarnedPoints;
    }

    public int Number => _item.Number;

    public string NumberText => string.Create(CultureInfo.CurrentCulture, $"{Number}.");

    public string Prompt => _item.Prompt;

    public string? ImageId => _item.ImageId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImagePreview))]
    public partial Bitmap? ImagePreview { get; private set; }

    public bool HasImagePreview => ImagePreview is not null;

    internal void ClearImagePreview() => ImagePreview = null;

    public string NumberedPrompt => _item.NumberedPrompt;

    public string HeaderText => _item.HeaderText;

    public string Verdict => _item.Verdict;

    public string AnswerText => _item.AnswerText;

    public bool IsPartial => _item.IsPartial;

    public bool HasVerdict => _item.HasVerdict;

    public bool IsCorrect => _item.IsCorrect;

    public bool IsIncorrect => _item.IsIncorrect;

    public bool ShowExpected => _item.ShowExpected;

    public string ExpectedAnswerText => _item.ExpectedAnswerText;

    public Guid QuestionId => _item.QuestionId;

    public bool IsManualOverride => _item.IsManualOverride;

    public bool IsProgramOutput =>
        _item.QuestionType == QuestionType.OpenText && _item.OpenTextMode == OpenTextMode.ProgramOutput;

    public int TotalPoints => _item.TotalPoints;

    public bool ShowPointsPicker => CanOverride && TotalPoints > 1;

    public IReadOnlyList<int> PointOptions { get; }

    [ObservableProperty]
    public partial int SelectedPoints { get; set; }

    public bool CanOverride =>
        _attemptSubmitted
        && _item.QuestionType == QuestionType.OpenText
        && _commands is not null;

    public bool ShowAccept => CanOverride && !_item.IsManualOverride && !_item.IsCorrect;

    public bool ShowRevert => CanOverride && _item.IsManualOverride;

    public bool ShowQuietPromoteLink => CanPromoteToKey && !ShowPromoteBanner;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowQuietPromoteLink))]
    public partial bool ShowPromoteBanner { get; set; }

    [ObservableProperty]
    public partial string PromoteBannerText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PromoteButtonText { get; set; } = string.Empty;

    public string QuietPromoteText =>
        string.Create(CultureInfo.CurrentCulture, $"Добавить «{Truncate(_item.RawSubmittedText)}» в ключ теста");

    [RelayCommand]
    private Task AcceptAsync() => OverrideAsync(_item.TotalPoints);

    [RelayCommand]
    private Task ApplySelectedPointsAsync() => OverrideAsync(SelectedPoints);

    [RelayCommand]
    private Task RevertAsync() => OverrideAsync(null);

    [RelayCommand]
    private void DismissPromoteBanner()
    {
        ShowPromoteBanner = false;
        _commands?.DismissPromote?.Invoke(_item.QuestionId);
    }

    [RelayCommand]
    private async Task PromoteToQuizKeyAsync()
    {
        if (_commands is null || string.IsNullOrWhiteSpace(_item.RawSubmittedText))
        {
            return;
        }

        try
        {
            var result = await _commands.AcceptKey(
                _commands.QuizId,
                _item.QuestionId,
                _item.RawSubmittedText,
                CancellationToken.None);
            var merged = !result.AddedToQuiz
                || _commands.MergeIntoEditor?.Invoke(_item.QuestionId, _item.RawSubmittedText) != false;

            _commands.DismissPromote?.Invoke(_item.QuestionId);
            ShowPromoteBanner = false;
            await _commands.ReloadAfterPromote();
            if (!merged)
            {
                _commands.ReportError(
                    "Ответ добавлен в ключ, но в открытом редакторе этот вопрос изменён — проверьте его перед сохранением.");
            }
            else if (!result.AddedToQuiz && result.RegradedAttemptsCount == 0)
            {
                _commands.ReportError("Этот ответ уже есть в ключе теста.");
            }
        }
        catch (QuizAttemptInvalidException ex)
        {
            _commands.ReportError(ex.Message);
        }
        catch (Exception)
        {
            _commands.ReportError("Не удалось добавить ответ в ключ.");
        }
    }

    private async Task OverrideAsync(int? earnedPoints)
    {
        if (_commands is null)
        {
            return;
        }

        try
        {
            var result = await _commands.OverrideGrade(
                _commands.AttemptId,
                _item.QuestionId,
                earnedPoints,
                CancellationToken.None);
            await _commands.ReloadAfterOverride(_item.QuestionId, result.OtherMatchingWrongCount);
        }
        catch (Exception)
        {
            _commands.ReportError("Не удалось обновить оценку.");
        }
    }

    private bool CanPromoteToKey =>
        CanOverride
        && (!_item.IsCorrect || _item.IsManualOverride)
        && HasPromotableAnswerText;

    private bool HasPromotableAnswerText =>
        !string.IsNullOrWhiteSpace(_item.RawSubmittedText)
        && (_item.OpenTextMode != OpenTextMode.Numeric
            || OpenTextMatcher.TryParseNumber(_item.RawSubmittedText, out _));

    internal void ApplyPromoteState(int otherMatchingWrongCount)
    {
        if (!CanPromoteToKey || otherMatchingWrongCount <= 0)
        {
            ShowPromoteBanner = false;
            return;
        }

        var truncated = Truncate(_item.RawSubmittedText);
        PromoteBannerText = string.Create(
            CultureInfo.CurrentCulture,
            $"Такой же ответ ещё у {otherMatchingWrongCount} {StudentsGenitive(otherMatchingWrongCount)}.");
        PromoteButtonText = string.Create(
            CultureInfo.CurrentCulture,
            $"Добавить «{truncated}» в ключ и пересчитать ({otherMatchingWrongCount + 1})");
        ShowPromoteBanner = true;
    }

    internal static string StudentsGenitive(int count) =>
        count % 10 == 1 && count % 100 != 11 ? "ученика" : "учеников";

    private static string Truncate(string text)
    {
        var flat = text.ReplaceLineEndings(" ").Trim();
        return flat.Length <= 40 ? flat : $"{flat[..39]}…";
    }
}
