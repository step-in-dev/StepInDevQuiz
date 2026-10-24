using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal sealed class FakeQuizFolderService : IQuizFolderService
{
    public Task<IReadOnlyList<QuizFolderSummary>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<QuizFolderSummary>>([]);
    }

    public Task<Guid> Create(string name, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task Rename(Guid id, string name, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task Delete(Guid id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
