using Avalonia.Controls;
using Avalonia.Controls.Templates;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop;

/// <summary>
/// Given a view model, returns the corresponding view if possible.
/// </summary>
public class ViewLocator : IDataTemplate
{
    public Control? Build(object? param) => param switch
    {
        null => null,
        QuizWorkspaceViewModel => new QuizWorkspaceView(),
        CrosswordWorkspaceViewModel => new CrosswordWorkspaceView(),
        TypingWorkspaceViewModel => new TypingWorkspaceView(),
        QuizEditorViewModel => new QuizEditorView(),
        CrosswordDetailsViewModel => new CrosswordDetailsView(),
        TypingTextEditorViewModel => new TypingTextEditorView(),
        TypingCatalogSettingsViewModel => new TypingCatalogSettingsView(),
        QuizAttemptsPanelViewModel => new QuizAttemptsPanelView(),
        TypingAttemptsPanelViewModel => new TypingAttemptsPanelView(),
        _ => new TextBlock { Text = "Не найдено: " + param.GetType().Name }
    };

    public bool Match(object? data) => data switch
    {
        QuizWorkspaceViewModel => true,
        CrosswordWorkspaceViewModel => true,
        TypingWorkspaceViewModel => true,
        QuizEditorViewModel => true,
        CrosswordDetailsViewModel => true,
        TypingTextEditorViewModel => true,
        TypingCatalogSettingsViewModel => true,
        QuizAttemptsPanelViewModel => true,
        TypingAttemptsPanelViewModel => true,
        _ => false
    };
}
