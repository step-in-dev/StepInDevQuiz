using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizEditorViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private readonly Guid _id;
    private readonly DateTimeOffset _createdAt;
    private DateTimeOffset _updatedAt;

    public QuizEditorViewModel(MainViewModel shell, QuizDraft draft)
    {
        _shell = shell;
        _id = draft.Id;
        _createdAt = draft.CreatedAt;
        _updatedAt = draft.UpdatedAt;
        Title = draft.Title;

        foreach (var question in draft.Questions)
        {
            Questions.Add(QuestionEditorViewModel.FromDraft(this, question));
        }

        RefreshDisplayNumbers();
    }

    public Guid Id => _id;

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public ObservableCollection<QuestionEditorViewModel> Questions { get; } = [];

    public event EventHandler? TitleChanged;

    public event EventHandler? QuestionAdded;

    partial void OnTitleChanged(string value) => TitleChanged?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void AddQuestion()
    {
        Questions.Add(QuestionEditorViewModel.CreateNew(this));
        RefreshDisplayNumbers();
        QuestionAdded?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RemoveQuestion(QuestionEditorViewModel? question)
    {
        if (question is not null)
        {
            Questions.Remove(question);
            RefreshDisplayNumbers();
        }
    }

    [RelayCommand]
    private void MoveQuestionUp(QuestionEditorViewModel? question)
    {
        if (question is null)
        {
            return;
        }

        var index = Questions.IndexOf(question);
        if (index > 0)
        {
            Questions.Move(index, index - 1);
            RefreshDisplayNumbers();
        }
    }

    [RelayCommand]
    private void MoveQuestionDown(QuestionEditorViewModel? question)
    {
        if (question is null)
        {
            return;
        }

        var index = Questions.IndexOf(question);
        if (index >= 0 && index < Questions.Count - 1)
        {
            Questions.Move(index, index + 1);
            RefreshDisplayNumbers();
        }
    }

    private void RefreshDisplayNumbers()
    {
        foreach (var question in Questions)
        {
            question.NotifyDisplayNumberChanged();
        }
    }

    public QuizDraft ToDraft()
    {
        return new QuizDraft(
            _id,
            Title ?? string.Empty,
            _createdAt,
            _updatedAt,
            Questions.Select(question => question.ToDraft()).ToList());
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            await SaveQuietAsync();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    public async Task SaveQuietAsync()
    {
        await _shell.UseDraftServiceAsync(service => service.Save(ToDraft()));
        Status = "Сохранено.";
    }
}
