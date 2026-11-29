using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class ChoiceEditorViewModel : ViewModelBase
{
    private bool _suppressEditNotifications;

    private ChoiceEditorViewModel(
        QuestionEditorViewModel question,
        Guid id,
        string text,
        bool isCorrect,
        string match)
    {
        Question = question;
        Id = id;
        Text = text;
        IsCorrect = isCorrect;
        Match = match;
    }

    public QuestionEditorViewModel Question { get; }

    public Guid Id { get; }

    public string RadioGroupName => Question.IsSingleChoice ? Question.GroupName : Id.ToString("N");

    public string TextPlaceholder => Question.IsMatching ? "Термин" : "Текст варианта";

    [ObservableProperty]
    public partial string Text { get; set; }

    [ObservableProperty]
    public partial string Match { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMarkedCorrect))]
    public partial bool IsCorrect { get; set; }

    public bool IsMarkedCorrect => IsCorrect && Question.IsChoiceQuestion;

    public static ChoiceEditorViewModel CreateNew(QuestionEditorViewModel question)
    {
        return new ChoiceEditorViewModel(question, Guid.NewGuid(), string.Empty, false, string.Empty);
    }

    public static ChoiceEditorViewModel FromContent(QuestionEditorViewModel question, ChoiceContent content)
    {
        return new ChoiceEditorViewModel(question, content.Id, content.Text, content.IsCorrect, content.Match);
    }

    public ChoiceContent ToContent()
    {
        return new ChoiceContent(Id, Text ?? string.Empty, IsCorrect, Match ?? string.Empty);
    }

    internal void ApplyContent(ChoiceContent content)
    {
        _suppressEditNotifications = true;
        try
        {
            if (!string.Equals(Text, content.Text, StringComparison.Ordinal))
            {
                Text = content.Text;
            }

            if (!string.Equals(Match, content.Match, StringComparison.Ordinal))
            {
                Match = content.Match;
            }

            if (IsCorrect != content.IsCorrect)
            {
                IsCorrect = content.IsCorrect;
            }
        }
        finally
        {
            _suppressEditNotifications = false;
        }
    }

    internal void NotifyRadioGroupNameChanged()
    {
        OnPropertyChanged(nameof(RadioGroupName));
        OnPropertyChanged(nameof(TextPlaceholder));
        OnPropertyChanged(nameof(IsMarkedCorrect));
    }

    partial void OnTextChanged(string value) => NotifyEditedIfActive();

    partial void OnMatchChanged(string value) => NotifyEditedIfActive();

    partial void OnIsCorrectChanged(bool value)
    {
        if (_suppressEditNotifications)
        {
            return;
        }

        if (value && Question.Type == QuestionType.SingleChoice)
        {
            Question.SelectCorrect(this);
        }

        Question.Editor.NotifyEdited();
    }

    private void NotifyEditedIfActive()
    {
        if (_suppressEditNotifications)
        {
            return;
        }

        Question.Editor.NotifyEdited();
    }
}
