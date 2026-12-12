using System.Text.Json;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizAttemptService : IQuizAttemptService
{
    private const string AttemptNotFoundMessage = "Попытка не найдена.";
    private readonly IQuizRepository _quizzes;
    private readonly IQuizAttemptRepository _attempts;
    private readonly IQuizRunRepository _runs;
    private readonly TimeProvider _timeProvider;

    public QuizAttemptService(
        IQuizRepository quizzes,
        IQuizAttemptRepository attempts,
        IQuizRunRepository runs,
        TimeProvider timeProvider)
    {
        _quizzes = quizzes;
        _attempts = attempts;
        _runs = runs;
        _timeProvider = timeProvider;
    }

    public async Task<TakingSettingsResponse> GetTakingSettings(string code, CancellationToken cancellationToken = default)
    {
        var quiz = await LoadQuiz(code, cancellationToken);
        var settings = ResolveSettings(quiz);
        return new TakingSettingsResponse(
            settings.CollectStudentInfo,
            settings.TimeLimitMinutes,
            settings.Practice);
    }

    public async Task<CreateAttemptResponse> CreateAttempt(
        string code, CreateAttemptRequest request,
        string? clientIpAddress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);

        var settings = ResolveSettings(quiz);
        if (!settings.CollectStudentInfo)
        {
            throw new QuizAttemptInvalidException("Сбор сведений об ученике для этого теста выключен.");
        }

        var fullName = NormalizeFullName(request.FullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");

        var openedAt = _timeProvider.GetUtcNow();
        var attempt = QuizAttempt.Open(
            quiz.Id, fullName, openedAt,
            clientIpAddress: NormalizeClientIpAddress(clientIpAddress),
            currentQuestion: 1, questionCount: quiz.Questions.Count);
        attempt.AssignRun((await _runs.EnsureActiveRun(quiz.Id, openedAt, cancellationToken)).Id);
        await _attempts.Add(attempt, cancellationToken);
        return new CreateAttemptResponse(attempt.Id, attempt.OpenedAt);
    }

    public async Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId, Guid? runId = null, CancellationToken cancellationToken = default)
    {
        var attempts = await _attempts.ListByQuizId(quizId, runId, cancellationToken);
        return attempts
            .Select(attempt => new QuizAttemptSummary(
                attempt.Id,
                attempt.FullName,
                attempt.Status,
                attempt.OpenedAt,
                attempt.SubmittedAt,
                attempt.Correct,
                attempt.Total,
                attempt.FocusLossCount,
                attempt.ClientIpAddress,
                attempt.ProgressUpdatedAt,
                attempt.CurrentQuestion,
                attempt.QuestionCount,
                attempt.RunId))
            .ToList();
    }

    public async Task<QuizAttemptDetail> GetDetail(Guid attemptId, CancellationToken cancellationToken = default)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptNotFoundMessage);

        var quiz = await _quizzes.GetById(attempt.QuizId, cancellationToken);
        Dictionary<Guid, string>? questionImageIds = null;
        if (quiz is not null)
        {
            foreach (var question in quiz.Questions.Where(q => !string.IsNullOrWhiteSpace(q.ImageId)))
            {
                questionImageIds ??= [];
                questionImageIds[question.Id] = question.ImageId!;
            }
        }

        return new QuizAttemptDetail(
            attempt.Id,
            attempt.AnswersJson,
            attempt.GradeJson,
            attempt.QuizSnapshotJson,
            questionImageIds);
    }

    public async Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteById(attemptId, cancellationToken);

    public async Task<int> DeleteAttempts(
        IReadOnlyList<Guid> attemptIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attemptIds);
        if (attemptIds.Count == 0 || attemptIds.Contains(Guid.Empty))
        {
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        }
        return await _attempts.DeleteByIds(attemptIds.Distinct().ToList(), cancellationToken);
    }

    public async Task RenameAttempt(Guid attemptId, string fullName, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeFullName(fullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");

        var updated = await _attempts.TryUpdateFullName(attemptId, normalized, cancellationToken);
        if (!updated)
        {
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        }
    }

    public async Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteByQuizId(quizId, cancellationToken);

    public async Task<QuizAttemptRegradeResult> OverrideQuestionGrade(
        Guid attemptId,
        Guid questionId,
        int? earnedPoints,
        CancellationToken cancellationToken = default)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        if (attempt.Status != QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptInvalidException("Пересчитать можно только завершённую попытку.");
        }

        var (submission, grade, snapshot) = QuizAttemptGradeJson.Parse(attempt);
        var updated = QuizAttemptRegrader.ApplyManualOverride(grade, snapshot, questionId, earnedPoints);
        attempt.ApplyRegrade(updated.Correct, updated.Total, QuizAttemptGradeJson.Serialize(updated));
        await _attempts.SaveChanges(cancellationToken);

        var snapshotQuestion = snapshot.Questions.LastOrDefault(item => item.Id == questionId);
        var updatedQuestion = updated.Questions.LastOrDefault(item => item.QuestionId == questionId);
        var totalPoints = updatedQuestion?.TotalPoints ?? snapshotQuestion?.Points ?? 0;
        var matchingWrong = earnedPoints is int pts && pts > 0 && pts == totalPoints
            ? QuizAttemptGradeJson.CountOtherMatchingWrong(
                await _attempts.ListSubmittedDetailsByQuizId(attempt.QuizId, runId: null, cancellationToken),
                attempt.Id,
                questionId,
                QuizAttemptGradeJson.SubmittedText(submission, questionId),
                snapshotQuestion?.OpenTextRule)
            : 0;
        return new QuizAttemptRegradeResult(updated.Correct, updated.Total, matchingWrong);
    }

    public async Task<AcceptOpenTextKeyResult> AcceptOpenTextAnswerForQuiz(
        Guid quizId,
        Guid questionId,
        string answerText,
        CancellationToken cancellationToken = default)
    {
        var quiz = await _quizzes.GetById(quizId, cancellationToken)
            ?? throw new QuizNotFoundException(quizId);
        var question = quiz.Questions.FirstOrDefault(item => item.Id == questionId);
        if (question is not { Type: QuestionType.OpenText })
        {
            throw new QuizAttemptInvalidException("Вопрос удалён из теста или больше не с открытым ответом.");
        }

        var added = quiz.TryAddOpenTextAcceptedAnswer(questionId, answerText, _timeProvider.GetUtcNow());
        if (!added && !OpenTextMatcher.IsMatch(answerText, question.AcceptedAnswer, question.OpenTextRule))
        {
            throw new QuizAttemptInvalidException(AcceptKeyRejectionMessage(question, answerText));
        }

        var attempts = await _attempts.ListSubmittedByQuizId(quizId, cancellationToken);
        var regraded = 0;
        foreach (var attempt in attempts)
        {
            QuizSubmission submission;
            QuizGrade grade;
            QuizSnapshot snapshot;
            try
            {
                (submission, grade, snapshot) = QuizAttemptGradeJson.Parse(attempt);
            }
            catch (QuizAttemptInvalidException)
            {
                continue;
            }

            var updated = QuizAttemptRegrader.RegradeOpenTextQuestion(grade, submission, snapshot, question);
            if (updated is null)
            {
                continue;
            }

            attempt.ApplyRegrade(updated.Correct, updated.Total, QuizAttemptGradeJson.Serialize(updated));
            regraded++;
        }

        if (added)
        {
            await _quizzes.SaveChanges(cancellationToken);
        }

        await _attempts.SaveChanges(cancellationToken);
        return new AcceptOpenTextKeyResult(added, question.OpenTextRule, regraded);
    }

    private static string AcceptKeyRejectionMessage(Question question, string answerText)
    {
        if (!OpenTextMatcher.TryPrepareAcceptedAnswer(answerText, question.OpenTextRule, out _))
        {
            return question.OpenTextRule?.Mode == OpenTextMode.Numeric
                ? "В ключ числового вопроса можно добавить только число."
                : "Пустой ответ нельзя добавить в ключ.";
        }

        return question.OpenTextRule?.AdditionalAcceptedAnswers?.Count >= QuizLimits.MaxAdditionalAcceptedAnswers
            ? $"В ключе уже {QuizLimits.MaxAdditionalAcceptedAnswers} дополнительных ответов — удалите лишние в редакторе."
            : "Не удалось добавить ответ в ключ.";
    }

    internal async Task EnsureOpenAttempt(
        QuizAggregate quiz,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptNotFoundMessage);

        EnsureAttemptBelongsToQuiz(quiz, attempt);

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }
    }

    /// <summary>
    /// Like <see cref="EnsureOpenAttempt"/>, but allows a missing attempt when
    /// <paramref name="fullName"/> can recreate it on submit (or collection is off).
    /// </summary>
    internal async Task EnsureOpenOrRecoverableAttempt(
        QuizAggregate quiz,
        Guid attemptId,
        string? fullName,
        bool collectStudentInfo,
        CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken);
        if (attempt is null)
        {
            if (collectStudentInfo && NormalizeFullName(fullName) is null)
            {
                throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
            }

            return;
        }

        EnsureAttemptBelongsToQuiz(quiz, attempt);

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }
    }

    private static void EnsureAttemptBelongsToQuiz(QuizAggregate quiz, QuizAttempt attempt)
    {
        if (attempt.QuizId != quiz.Id)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тесту.");
        }
    }

    internal async Task CompleteAttempt(
        QuizAggregate quiz,
        Guid attemptId,
        QuizSubmission submission,
        QuizGrade grade,
        bool collectStudentInfo,
        string? clientIpAddress,
        CancellationToken cancellationToken)
    {
        var answersJson = SerializeAnswersJson(submission);
        var gradeJson = JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade);
        var snapshotJson = JsonSerializer.Serialize(
            QuizSnapshotBuilder.FromQuiz(quiz),
            QuizSnapshotJsonContext.Default.QuizSnapshot);
        var submittedAt = _timeProvider.GetUtcNow();
        var normalizedIp = NormalizeClientIpAddress(clientIpAddress);

        var attempt = await _attempts.GetById(attemptId, cancellationToken);
        if (attempt is not null)
        {
            EnsureAttemptBelongsToQuiz(quiz, attempt);

            if (attempt.Status == QuizAttemptStatus.Submitted)
            {
                throw new QuizAttemptConflictException();
            }

            attempt.Submit(new QuizAttemptProgress(
                grade.Correct,
                grade.Total,
                answersJson,
                gradeJson,
                snapshotJson,
                submittedAt,
                submission.FocusLossCount,
                normalizedIp,
                submission.CurrentQuestion,
                quiz.Questions.Count));
            await _attempts.SaveChanges(cancellationToken);
            return;
        }

        // Attempt was deleted while the student was still answering: recreate and submit
        // with the same id when FullName is available so answers are not lost.
        var fullName = NormalizeFullName(submission.FullName);
        if (fullName is null)
        {
            if (collectStudentInfo)
            {
                throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
            }

            return;
        }

        var recreated = QuizAttempt.Open(quiz.Id, fullName, submittedAt, attemptId);
        recreated.AssignRun((await _runs.EnsureActiveRun(quiz.Id, submittedAt, cancellationToken)).Id);
        recreated.Submit(new QuizAttemptProgress(
            grade.Correct,
            grade.Total,
            answersJson,
            gradeJson,
            snapshotJson,
            submittedAt,
            submission.FocusLossCount,
            normalizedIp,
            submission.CurrentQuestion,
            quiz.Questions.Count));
        await _attempts.Add(recreated, cancellationToken);
    }

    internal async Task SaveProgress(
        QuizAggregate quiz,
        Guid attemptId,
        QuizSubmission submission,
        QuizGrade grade,
        string? clientIpAddress,
        CancellationToken cancellationToken)
    {
        var answersJson = SerializeAnswersJson(submission);
        var gradeJson = JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade);
        var snapshotJson = JsonSerializer.Serialize(
            QuizSnapshotBuilder.FromQuiz(quiz),
            QuizSnapshotJsonContext.Default.QuizSnapshot);

        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptNotFoundMessage);

        EnsureAttemptBelongsToQuiz(quiz, attempt);

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }

        var progressUpdatedAt = _timeProvider.GetUtcNow();
        var normalizedIp = NormalizeClientIpAddress(clientIpAddress);
        attempt.SaveProgress(new QuizAttemptProgress(
            grade.Correct,
            grade.Total,
            answersJson,
            gradeJson,
            snapshotJson,
            progressUpdatedAt,
            submission.FocusLossCount,
            normalizedIp,
            submission.CurrentQuestion,
            quiz.Questions.Count));

        var saved = await _attempts.TryUpdateProgressIfOpened(
            attempt.Id,
            new QuizAttemptProgress(
                attempt.Correct!.Value,
                attempt.Total!.Value,
                attempt.AnswersJson!,
                attempt.GradeJson!,
                attempt.QuizSnapshotJson!,
                progressUpdatedAt,
                attempt.FocusLossCount,
                attempt.ClientIpAddress,
                attempt.CurrentQuestion,
                attempt.QuestionCount),
            cancellationToken);
        if (!saved)
        {
            throw new QuizAttemptConflictException();
        }
    }

    /// <summary>
    /// Persist answers without embedding live pacing (<see cref="QuizSubmission.CurrentQuestion"/>).
    /// </summary>
    private static string SerializeAnswersJson(QuizSubmission submission) =>
        JsonSerializer.Serialize(
            submission with { CurrentQuestion = null },
            QuizSnapshotJsonContext.Default.QuizSubmission);

    internal static string? NormalizeFullName(string? fullName)
    {
        var trimmed = (fullName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        if (trimmed.Length > QuizAttemptLimits.FullNameMaxLength)
        {
            throw new QuizAttemptInvalidException(
                $"ФИО не длиннее {QuizAttemptLimits.FullNameMaxLength} символов.");
        }

        return trimmed;
    }

    /// <summary>
    /// Hosting-captured IPs must never fail a student submit. Oversized or empty values
    /// become null; a trailing <c>%scope</c> is stripped as defense in depth.
    /// </summary>
    internal static string? NormalizeClientIpAddress(string? clientIpAddress)
    {
        var trimmed = (clientIpAddress ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        var scopeSeparator = trimmed.IndexOf('%');
        if (scopeSeparator >= 0)
        {
            trimmed = trimmed[..scopeSeparator];
        }

        if (trimmed.Length == 0 || trimmed.Length > QuizAttemptLimits.ClientIpAddressMaxLength)
        {
            return null;
        }

        return trimmed;
    }

    internal static TakingSettings ResolveSettings(QuizAggregate quiz) =>
        TakingSettings.Resolve(quiz);

    private async Task<QuizAggregate> LoadQuiz(string code, CancellationToken cancellationToken)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw QuizNotFoundException.ForCode(code);

        return await _quizzes.GetByCode(normalized, cancellationToken)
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
}
