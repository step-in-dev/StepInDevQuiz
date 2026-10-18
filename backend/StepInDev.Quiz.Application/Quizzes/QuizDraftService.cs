using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizDraftService : IQuizDraftService
{
    private readonly IQuizRepository _repository;
    private readonly TimeProvider _timeProvider;

    public QuizDraftService(IQuizRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default)
    {
        if (folderId is Guid id)
        {
            _ = await _repository.GetFolderById(id, cancellationToken)
                ?? throw new QuizFolderNotFoundException(id);
        }

        var quiz = Domain.Quizzes.Quiz.Create(_timeProvider, folderId);
        await _repository.Add(quiz, cancellationToken);
        return quiz.Id;
    }

    public async Task Save(QuizDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var quiz = await _repository.GetById(draft.Id, cancellationToken)
            ?? throw new QuizNotFoundException(draft.Id);

        var now = _timeProvider.GetUtcNow();
        quiz.ReplaceContent(draft.Title, ToQuestions(draft.Questions), now);
        quiz.SetTakingSettings(
            draft.OverrideTakingSettings,
            draft.CollectStudentInfo,
            draft.TimeLimitMinutes,
            now);
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task<QuizDraft> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await _repository.GetById(id, cancellationToken)
            ?? throw new QuizNotFoundException(id);

        return ToDraft(quiz);
    }

    public Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default)
    {
        return _repository.ListSummaries(cancellationToken);
    }

    public Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        return _repository.ListLibrary(cancellationToken);
    }

    public async Task MoveToFolder(Guid quizId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        if (folderId is Guid id)
        {
            _ = await _repository.GetFolderById(id, cancellationToken)
                ?? throw new QuizFolderNotFoundException(id);
        }

        var quiz = await _repository.GetById(quizId, cancellationToken)
            ?? throw new QuizNotFoundException(quizId);

        quiz.MoveToFolder(folderId, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await _repository.GetById(id, cancellationToken)
            ?? throw new QuizNotFoundException(id);

        await _repository.Remove(quiz, cancellationToken);
    }

    public async Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await _repository.GetById(id, cancellationToken)
            ?? throw new QuizNotFoundException(id);

        for (var attempt = 0; attempt < 16; attempt++)
        {
            quiz.RegenerateCode(_timeProvider.GetUtcNow());
            if (!await _repository.IsCodeTaken(quiz.Code, quiz.Id, cancellationToken))
            {
                await _repository.SaveChanges(cancellationToken);
                return quiz.Code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код теста.");
    }

    private static QuizDraft ToDraft(Domain.Quizzes.Quiz quiz)
    {
        return new QuizDraft(
            quiz.Id,
            quiz.Title,
            quiz.Code,
            quiz.CreatedAt,
            quiz.UpdatedAt,
            quiz.Questions.OrderBy(question => question.Order).Select(ToQuestionDraft).ToList(),
            quiz.OverrideTakingSettings,
            quiz.CollectStudentInfo,
            quiz.TimeLimitMinutes);
    }

    private static QuestionDraft ToQuestionDraft(Question question)
    {
        return new QuestionDraft(
            question.Id,
            question.Prompt,
            question.Type,
            question.AcceptedAnswer,
            question.Choices.OrderBy(choice => choice.Order).Select(choice => new ChoiceDraft(choice.Id, choice.Text, choice.IsCorrect, choice.Match)).ToList(),
            question.Points);
    }

    private static List<Question> ToQuestions(IReadOnlyList<QuestionDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);

        return drafts
            .Select(draft => Question.Create(
                draft.Id,
                draft.Prompt,
                draft.Type,
                draft.AcceptedAnswer,
                draft.Choices.Select(choice => Choice.Create(choice.Id, choice.Text, choice.IsCorrect, choice.Match)).ToList(),
                draft.Points))
            .ToList();
    }
}
