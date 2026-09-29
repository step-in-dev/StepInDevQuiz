using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuestionEditorViewModel : ViewModelBase
{
    private QuestionEditorViewModel(QuizEditorViewModel editor, Guid id, string prompt)
    {
        Editor = editor;
        Id = id;
        GroupName = id.ToString("N");
        Prompt = prompt;
    }

    public QuizEditorViewModel Editor { get; }

    public Guid Id { get; }

    public string GroupName { get; }

    [ObservableProperty]
    public partial string Prompt { get; set; } = string.Empty;

    public ObservableCollection<ChoiceEditorViewModel> Choices { get; } = [];

    public static QuestionEditorViewModel CreateNew(QuizEditorViewModel editor)
    {
        var question = new QuestionEditorViewModel(editor, Guid.NewGuid(), string.Empty);
        question.Choices.Add(ChoiceEditorViewModel.CreateNew(question));
        question.Choices.Add(ChoiceEditorViewModel.CreateNew(question));
        return question;
    }

    public static QuestionEditorViewModel FromDraft(QuizEditorViewModel editor, QuestionDraft draft)
    {
        var question = new QuestionEditorViewModel(editor, draft.Id, draft.Prompt);
        foreach (var choice in draft.Choices)
        {
            question.Choices.Add(ChoiceEditorViewModel.FromDraft(question, choice));
        }

        return question;
    }

    public QuestionDraft ToDraft()
    {
        return new QuestionDraft(
            Id,
            Prompt ?? string.Empty,
            Choices.Select(choice => choice.ToDraft()).ToList());
    }

    [RelayCommand]
    private void AddChoice()
    {
        Choices.Add(ChoiceEditorViewModel.CreateNew(this));
    }

    [RelayCommand]
    private void RemoveChoice(ChoiceEditorViewModel? choice)
    {
        if (choice is not null)
        {
            Choices.Remove(choice);
        }
    }

    [RelayCommand]
    private void MoveChoiceUp(ChoiceEditorViewModel? choice)
    {
        if (choice is null)
        {
            return;
        }

        var index = Choices.IndexOf(choice);
        if (index > 0)
        {
            Choices.Move(index, index - 1);
        }
    }

    [RelayCommand]
    private void MoveChoiceDown(ChoiceEditorViewModel? choice)
    {
        if (choice is null)
        {
            return;
        }

        var index = Choices.IndexOf(choice);
        if (index >= 0 && index < Choices.Count - 1)
        {
            Choices.Move(index, index + 1);
        }
    }

    internal void SelectCorrect(ChoiceEditorViewModel selected)
    {
        foreach (var choice in Choices)
        {
            var isSelected = ReferenceEquals(choice, selected);
            if (choice.IsCorrect != isSelected)
            {
                choice.IsCorrect = isSelected;
            }
        }
    }
}
