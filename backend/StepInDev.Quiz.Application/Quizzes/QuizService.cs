using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizService : IQuizService
{
    private readonly IQuizRepository _repository;
    private readonly IQuizImageRepository _images;
    private readonly IMarkScaleRepository _markScales;
    private readonly INewQuizDefaultsStore _newQuizDefaults;
    private readonly TimeProvider _timeProvider;
    private readonly IJoinCodeService? _joinCodes;

    public QuizService(
        IQuizRepository repository,
        IQuizImageRepository images,
        IMarkScaleRepository markScales,
        INewQuizDefaultsStore newQuizDefaults,
        TimeProvider timeProvider,
        IJoinCodeService? joinCodes = null)
    {
        _repository = repository;
        _images = images;
        _markScales = markScales;
        _newQuizDefaults = newQuizDefaults;
        _timeProvider = timeProvider;
        _joinCodes = joinCodes;
    }

    public async Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default)
    {
        if (folderId is Guid id)
        {
            _ = await _repository.GetFolderById(id, cancellationToken)
                ?? throw new QuizFolderNotFoundException(id);
        }

        var defaults = (await _newQuizDefaults.Load(cancellationToken)).Normalized();
        var markScaleId = await _markScales.GetDefaultId(cancellationToken);
        var code = await NextUniqueCode(exceptQuizId: null, cancellationToken);
        var quiz = Domain.Quizzes.Quiz.Create(
            _timeProvider,
            folderId,
            defaults.Mode,
            defaults.TimeLimitMinutes,
            markScaleId,
            defaults.QuestionShuffle,
            code);
        await _repository.Add(quiz, cancellationToken);
        return quiz.Id;
    }

    public async Task Save(QuizContent content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        var quiz = await _repository.GetById(content.Id, cancellationToken)
            ?? throw new QuizNotFoundException(content.Id);

        await EnsureImagesExist(content.Questions, cancellationToken);

        var markScaleId = content.MarkScaleId;
        if (markScaleId is Guid scaleId && !await _markScales.Exists(scaleId, cancellationToken))
        {
            markScaleId = null;
        }

        var now = _timeProvider.GetUtcNow();
        quiz.ReplaceContent(content.Title, ToQuestions(content.Questions), now);
        quiz.SetTakingSettings(
            content.Mode,
            content.TimeLimitMinutes,
            markScaleId,
            content.QuestionShuffle,
            now);
        await _repository.SaveChanges(cancellationToken);
    }

    private async Task EnsureImagesExist(
        IReadOnlyList<QuestionContent> questions,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < questions.Count; index++)
        {
            var imageId = questions[index].ImageId;
            if (string.IsNullOrWhiteSpace(imageId))
            {
                continue;
            }

            // Match EnsureIntegrity wording for bad hashes; only then check storage.
            if (!QuizImage.IsValidId(imageId))
            {
                throw new InvalidQuizException(
                    $"У вопроса {index + 1} неверный идентификатор изображения.");
            }

            if (!await _images.Exists(imageId, cancellationToken))
            {
                throw new InvalidQuizException($"Изображение вопроса {index + 1} не найдено.");
            }
        }
    }

    public async Task<QuizContent> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await _repository.GetById(id, cancellationToken)
            ?? throw new QuizNotFoundException(id);

        return ToContent(quiz);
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

        var code = await NextUniqueCode(quiz.Id, cancellationToken);
        quiz.SetCode(code, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
        return quiz.Code;
    }

    private async Task<string> NextUniqueCode(Guid? exceptQuizId, CancellationToken cancellationToken)
    {
        if (_joinCodes is not null)
        {
            return await _joinCodes.GenerateUnique(
                exceptQuizId: exceptQuizId,
                cancellationToken: cancellationToken);
        }

        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (!await _repository.IsCodeTaken(code, exceptQuizId, cancellationToken)
                && !BuiltInTypingCodes.IsTaken(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код теста.");
    }

    private static QuizContent ToContent(Domain.Quizzes.Quiz quiz)
    {
        return new QuizContent(
            quiz.Id,
            quiz.Title,
            quiz.Code,
            quiz.CreatedAt,
            quiz.UpdatedAt,
            quiz.Questions.OrderBy(question => question.Order).Select(ToQuestionContent).ToList(),
            quiz.Mode,
            quiz.TimeLimitMinutes,
            quiz.MarkScaleId,
            quiz.QuestionShuffle);
    }

    private static QuestionContent ToQuestionContent(Question question)
    {
        return new QuestionContent(
            question.Id,
            question.Prompt,
            question.Type,
            question.AcceptedAnswer,
            question.Choices.OrderBy(choice => choice.Order).Select(choice => new ChoiceContent(choice.Id, choice.Text, choice.IsCorrect, choice.Match)).ToList(),
            question.Points,
            question.ImageId,
            question.OpenTextRule);
    }

    private static List<Question> ToQuestions(IReadOnlyList<QuestionContent> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);

        return questions
            .Select(question => Question.Create(
                question.Id,
                question.Prompt,
                question.Type,
                question.AcceptedAnswer,
                question.Choices.Select(choice => Choice.Create(choice.Id, choice.Text, choice.IsCorrect, choice.Match)).ToList(),
                new QuestionOptions(
                    question.Points,
                    question.ImageId,
                    question.OpenTextRule)))
            .ToList();
    }
}
