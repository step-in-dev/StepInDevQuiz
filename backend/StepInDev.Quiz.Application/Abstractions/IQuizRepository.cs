using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizRepository
{
    Task Add(QuizAggregate quiz, CancellationToken cancellationToken = default);

    Task<QuizAggregate?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<QuizAggregate?> GetByCode(string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether <paramref name="code"/> is already used by another quiz.
    /// Must not disturb change-tracker child bookkeeping for a quiz loaded via <see cref="GetById"/>.
    /// </summary>
    Task<bool> IsCodeTaken(string code, Guid? exceptQuizId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizSummary>> ListSummaries(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task AddFolder(QuizFolder folder, CancellationToken cancellationToken = default);

    Task<QuizFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default);

    Task<QuizFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizFolderSummary>> ListFolders(CancellationToken cancellationToken = default);

    Task Remove(QuizAggregate quiz, CancellationToken cancellationToken = default);

    Task RemoveQuizzesInFolder(Guid folderId, CancellationToken cancellationToken = default);

    Task RemoveFolder(QuizFolder folder, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
