using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;
using QuizImage = StepInDev.Quiz.Domain.Quizzes.QuizImage;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizTakingService : IQuizTakingService
{
    public const string SingleChoiceType = "single-choice";
    public const string MultipleChoiceType = "multiple-choice";
    public const string OpenTextType = "open-text";
    public const string OrderType = "order";
    public const string MatchingType = "matching";
    public const string UntitledTitle = "Без названия";

    private readonly IQuizRepository _repository;
    private readonly IQuizImageRepository _images;
    private readonly QuizAttemptService _attempts;

    public QuizTakingService(
        IQuizRepository repository,
        IQuizImageRepository images,
        QuizAttemptService attempts)
    {
        _repository = repository;
        _images = images;
        _attempts = attempts;
    }

    public async Task<bool> ExistsByCode(string code, CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalizeUserCode(code);
        if (normalized is null)
        {
            return false;
        }

        return await _repository.IsCodeTaken(normalized, exceptQuizId: null, cancellationToken);
    }

    public async Task<StudentTestDocument> GetStudentDocument(
        string code,
        Guid? attemptId = null,
        CancellationToken cancellationToken = default)
    {
        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);

        var settings = QuizAttemptService.ResolveSettings(quiz);
        if (settings.CollectStudentInfo)
        {
            if (attemptId is null || attemptId == Guid.Empty)
            {
                throw new QuizAttemptInvalidException("Нужна попытка с ФИО.");
            }

            await _attempts.EnsureOpenAttempt(quiz, attemptId.Value, cancellationToken);
        }

        var imageIds = quiz.Questions
            .Select(question => question.ImageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal);
        var images = await _images.GetMetadata(imageIds, cancellationToken);
        var canonical = StudentContent.BuildCanonicalQuestions(quiz, images);
        return new StudentTestDocument(
            quiz.Id.ToString(),
            StudentTitle(quiz.Title),
            StudentContent.ForDelivery(canonical, quiz),
            settings.TimeLimitMinutes,
            settings.ForwardOnly,
            settings.Practice,
            settings.Practice ? null : quiz.QuestionShuffle);
    }

    public async Task<QuizImageData> GetImage(
        string code,
        string imageId,
        CancellationToken cancellationToken = default)
    {
        if (!QuizImage.IsValidId(imageId) || string.IsNullOrWhiteSpace(imageId))
        {
            throw QuizNotFoundException.ForCode(code);
        }

        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);

        if (!quiz.Questions.Any(question => question.ImageId == imageId))
        {
            throw QuizNotFoundException.ForCode(code);
        }

        var image = await _images.GetById(imageId, cancellationToken)
            ?? throw QuizNotFoundException.ForCode(code);

        return new QuizImageData(image.Id, image.ContentType, image.Width, image.Height, image.Data);
    }

    public async Task<QuizGrade> Grade(
        string code,
        QuizSubmission submission,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);

        EnsureAnswerTextLengths(submission);
        EnsureSubmissionShape(submission);

        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);
        submission = NormalizeAnswerTexts(submission, quiz);

        var settings = QuizAttemptService.ResolveSettings(quiz);
        var attemptId = submission.AttemptId;
        var hasAttempt = attemptId is Guid id && id != Guid.Empty;

        if (settings.CollectStudentInfo && !hasAttempt)
        {
            throw new QuizAttemptInvalidException("Нужна попытка с ФИО.");
        }

        // Collection may have been turned off after open: still finish a valid open attempt
        // so it is not left stuck as Opened while a score is returned.
        // Missing attempts are recovered in CompleteAttempt when FullName is present.
        if (hasAttempt)
        {
            await _attempts.EnsureOpenOrRecoverableAttempt(
                quiz,
                attemptId!.Value,
                submission.FullName,
                settings.CollectStudentInfo,
                cancellationToken);
        }

        var grade = GradeQuiz(quiz, submission);

        if (hasAttempt)
        {
            await _attempts.CompleteAttempt(
                quiz,
                attemptId!.Value,
                submission,
                grade,
                settings.CollectStudentInfo,
                clientIpAddress,
                cancellationToken);
        }

        return grade;
    }

    public async Task SaveProgress(
        string code,
        QuizSubmission submission,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);

        EnsureAnswerTextLengths(submission);
        EnsureSubmissionShape(submission);

        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);
        submission = NormalizeAnswerTexts(submission, quiz);

        var settings = QuizAttemptService.ResolveSettings(quiz);
        var attemptId = submission.AttemptId;
        var hasAttempt = attemptId is Guid id && id != Guid.Empty;

        if (!hasAttempt)
        {
            throw new QuizAttemptInvalidException("Нужна попытка с ФИО.");
        }

        if (!settings.CollectStudentInfo)
        {
            throw new QuizAttemptInvalidException("Сбор сведений об ученике для этого теста выключен.");
        }

        var grade = GradeQuiz(quiz, submission);
        await _attempts.SaveProgress(
            quiz,
            attemptId!.Value,
            submission,
            grade,
            clientIpAddress,
            cancellationToken);
    }

    private async Task<QuizAggregate> LoadQuiz(string code, CancellationToken cancellationToken)
    {
        var normalized = JoinCode.TryNormalizeUserCode(code)
            ?? throw QuizNotFoundException.ForCode(code);

        return await _repository.GetByCode(normalized, cancellationToken)
            ?? throw QuizNotFoundException.ForCode(normalized);
    }

    private static void EnsureReady(QuizAggregate quiz)
    {
        var issues = quiz.EvaluateReadiness();
        if (issues.Count > 0)
        {
            throw new QuizNotReadyException(quiz.Id, issues);
        }
    }

    private static void EnsureAnswerTextLengths(QuizSubmission submission)
    {
        // Reject oversize raw payloads before Trim so a padded megabyte never sits in memory
        // longer than the request body already required, and cannot pass a trim-only check.
        if ((submission.Answers ?? []).Any(answer =>
                answer.Text is { Length: > QuizAttemptLimits.AnswerTextMaxLength }))
        {
            throw new QuizAttemptInvalidException(
                $"Ответ не длиннее {QuizAttemptLimits.AnswerTextMaxLength} символов.");
        }
    }

    private static QuizSubmission NormalizeAnswerTexts(QuizSubmission submission, QuizAggregate quiz)
    {
        var answers = submission.Answers ?? [];
        var byId = quiz.Questions.ToDictionary(question => question.Id);
        var normalized = new List<SubmittedAnswer>(answers.Count);
        foreach (var answer in answers)
        {
            var text = answer.Text;
            if (text is not null)
            {
                var preserveIndent = byId.TryGetValue(answer.QuestionId, out var question)
                    && question.OpenTextRule?.Mode == OpenTextMode.ProgramOutput;
                text = preserveIndent ? text : text.Trim();
            }

            normalized.Add(new SubmittedAnswer(answer.QuestionId, answer.ChoiceIds, text));
        }

        return new QuizSubmission(
            normalized,
            submission.AttemptId,
            submission.FullName,
            NormalizeFocusLossCount(submission.FocusLossCount),
            NormalizeCurrentQuestion(submission.CurrentQuestion, quiz.Questions.Count));
    }

    private static int? NormalizeFocusLossCount(int? focusLossCount)
    {
        if (focusLossCount is null)
        {
            return null;
        }

        if (focusLossCount < 0)
        {
            throw new QuizAttemptInvalidException("Число уходов с страницы не может быть отрицательным.");
        }

        return Math.Min(focusLossCount.Value, QuizAttemptLimits.MaxFocusLossCount);
    }

    private static int? NormalizeCurrentQuestion(int? currentQuestion, int questionCount)
    {
        if (currentQuestion is null)
        {
            return null;
        }

        if (currentQuestion < 1)
        {
            throw new QuizAttemptInvalidException("Номер текущего вопроса должен быть положительным.");
        }

        return Math.Min(currentQuestion.Value, questionCount);
    }

    private static void EnsureSubmissionShape(QuizSubmission submission)
    {
        var answers = submission.Answers ?? [];
        if (answers.Count > QuizAttemptLimits.MaxQuestionsPerQuiz)
        {
            throw new QuizAttemptInvalidException(
                $"Слишком много ответов (не больше {QuizAttemptLimits.MaxQuestionsPerQuiz}).");
        }

        if (answers.Any(answer =>
                answer.ChoiceIds is { Count: > QuizAttemptLimits.MaxChoicesPerQuestion }))
        {
            throw new QuizAttemptInvalidException(
                $"Слишком много выбранных вариантов (не больше {QuizAttemptLimits.MaxChoicesPerQuestion}).");
        }
    }

    private static string StudentTitle(string title)
    {
        return string.IsNullOrWhiteSpace(title) ? UntitledTitle : title;
    }

    private static QuizGrade GradeQuiz(QuizAggregate quiz, QuizSubmission submission)
    {
        var answersByQuestionId = new Dictionary<Guid, SubmittedAnswer>();
        foreach (var answer in submission.Answers ?? [])
        {
            if (answer.QuestionId == Guid.Empty)
            {
                continue;
            }

            answersByQuestionId[answer.QuestionId] = answer;
        }

        var questions = quiz.Questions.OrderBy(question => question.Order).ToList();
        var grades = new List<QuestionGrade>(questions.Count);
        var earnedPoints = 0;
        var totalPoints = 0;
        foreach (var question in questions)
        {
            totalPoints += question.Points;
            answersByQuestionId.TryGetValue(question.Id, out var answer);
            var earned = GradeQuestion(question, answer);
            var isCorrect = earned == question.Points;
            earnedPoints += earned;

            grades.Add(new QuestionGrade(question.Id, isCorrect, earned, question.Points));
        }

        return new QuizGrade(earnedPoints, totalPoints, grades);
    }

    private static int GradeQuestion(Question question, SubmittedAnswer? answer)
    {
        return question.Type switch
        {
            QuestionType.SingleChoice => GradeSingleChoice(question, answer) ? question.Points : 0,
            QuestionType.MultipleChoice => GradeMultipleChoice(question, answer),
            QuestionType.OpenText => GradeOpenText(question, answer) ? question.Points : 0,
            QuestionType.Order or QuestionType.Matching => GradeOrder(question, answer) ? question.Points : 0,
            _ => 0
        };
    }

    private static bool GradeSingleChoice(Question question, SubmittedAnswer? answer)
    {
        if (answer?.ChoiceIds is not { Count: 1 })
        {
            return false;
        }

        var selectedId = answer.ChoiceIds[0];
        foreach (var choice in question.Choices)
        {
            if (choice.Id == selectedId)
            {
                return choice.IsCorrect;
            }
        }

        return false;
    }

    private static int GradeMultipleChoice(Question question, SubmittedAnswer? answer)
    {
        var correct = question.Choices
            .Where(choice => choice.IsCorrect)
            .Select(choice => choice.Id)
            .ToHashSet();
        if (correct.Count == 0)
        {
            return 0;
        }

        var selected = (answer?.ChoiceIds ?? []).ToHashSet();
        var correctSelected = 0;
        var wrongSelected = 0;
        foreach (var choiceId in selected)
        {
            if (correct.Contains(choiceId))
            {
                correctSelected++;
            }
            else
            {
                wrongSelected++;
            }
        }

        var net = Math.Max(0, correctSelected - wrongSelected);
        return net * question.Points / correct.Count;
    }

    private static bool GradeOpenText(Question question, SubmittedAnswer? answer) =>
        OpenTextMatcher.IsMatch(answer?.Text, question.AcceptedAnswer, question.OpenTextRule);

    private static bool GradeOrder(Question question, SubmittedAnswer? answer)
    {
        var submitted = answer?.ChoiceIds;
        if (submitted is null)
        {
            return false;
        }

        var expected = question.Choices.OrderBy(choice => choice.Order).Select(choice => choice.Id);
        return submitted.SequenceEqual(expected);
    }
}
