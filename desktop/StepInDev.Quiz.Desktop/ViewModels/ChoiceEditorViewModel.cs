using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class ChoiceEditorViewModel : ViewModelBase
{
    private ChoiceEditorViewModel(QuestionEditorViewModel question, Guid id, string text, bool isCorrect)
    {
        Question = question;
        Id = id;
        Text = text;
        IsCorrect = isCorrect;
    }

    public QuestionEditorViewModel Question { get; }

    public Guid Id { get; }

    public string RadioGroupName => Question.IsSingleChoice ? Question.GroupName : Id.ToString("N");

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsCorrect { get; set; }

    public static ChoiceEditorViewModel CreateNew(QuestionEditorViewModel question)
    {
        return new ChoiceEditorViewModel(question, Guid.NewGuid(), string.Empty, false);
    }

    public static ChoiceEditorViewModel FromDraft(QuestionEditorViewModel question, ChoiceDraft draft)
    {
        return new ChoiceEditorViewModel(question, draft.Id, draft.Text, draft.IsCorrect);
    }

    public ChoiceDraft ToDraft()
    {
        return new ChoiceDraft(Id, Text ?? string.Empty, IsCorrect);
    }

    internal void NotifyRadioGroupNameChanged()
    {
        OnPropertyChanged(nameof(RadioGroupName));
    }

    partial void OnIsCorrectChanged(bool value)
    {
        if (value && Question.Type == QuestionType.SingleChoice)
        {
            Question.SelectCorrect(this);
        }
    }
}
