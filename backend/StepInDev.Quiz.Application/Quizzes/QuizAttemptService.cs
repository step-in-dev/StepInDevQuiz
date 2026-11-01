using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizAttemptService : IQuizAttemptService
{
    internal static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IQuizRepository _quizzes;
    private readonly IQuizAttemptRepository _attempts;
    private readonly ITakingPreferencesStore _takingPreferences;
    private readonly TimeProvider _timeProvider;

    public QuizAttemptService(
        IQuizRepository quizzes,
        IQuizAttemptRepository attempts,
        ITakingPreferencesStore takingPreferences,
        TimeProvider timeProvider)
    {
        _quizzes = quizzes;
        _attempts = attempts;
        _takingPreferences = takingPreferences;
        _timeProvider = timeProvider;
    }

    public async Task<TakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
        var quiz = await LoadQuiz(code, cancellationToken);
        var settings = await ResolveSettings(quiz, cancellationToken);
        return new TakingSettingsResponse(settings.CollectStudentInfo, settings.TimeLimitMinutes);
    }

    public async Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);

        var settings = await ResolveSettings(quiz, cancellationToken);
        if (!settings.CollectStudentInfo)
        {
            throw new QuizAttemptInvalidException("Сбор сведений об ученике для этого теста выключен.");
        }

        var fullName = NormalizeFullName(request.FullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");

        var attempt = QuizAttempt.Open(quiz.Id, fullName, _timeProvider.GetUtcNow());
        await _attempts.Add(attempt, cancellationToken);
        return new CreateAttemptResponse(attempt.Id, attempt.OpenedAt);
    }

    public async Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var attempts = await _attempts.ListByQuizId(quizId, cancellationToken);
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
                attempt.ClientIpAddress))
            .ToList();
    }

    public async Task<QuizAttemptDetail> GetDetail(
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");

        return new QuizAttemptDetail(
            attempt.Id,
            attempt.AnswersJson,
            attempt.GradeJson,
            attempt.QuizSnapshotJson);
    }

    public async Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteById(attemptId, cancellationToken);

    public async Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteByQuizId(quizId, cancellationToken);

    internal async Task EnsureOpenAttempt(
        QuizAggregate quiz,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");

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
                throw new QuizAttemptInvalidException("Попытка не найдена.");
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
        var answersJson = JsonSerializer.Serialize(submission, SnapshotJsonOptions);
        var gradeJson = JsonSerializer.Serialize(grade, SnapshotJsonOptions);
        var snapshotJson = JsonSerializer.Serialize(QuizSnapshotBuilder.FromQuiz(quiz), SnapshotJsonOptions);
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

            attempt.Submit(
                grade.Correct,
                grade.Total,
                answersJson,
                gradeJson,
                snapshotJson,
                submittedAt,
                submission.FocusLossCount,
                normalizedIp);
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
                throw new QuizAttemptInvalidException("Попытка не найдена.");
            }

            return;
        }

        var recreated = QuizAttempt.Open(quiz.Id, fullName, submittedAt, attemptId);
        recreated.Submit(
            grade.Correct,
            grade.Total,
            answersJson,
            gradeJson,
            snapshotJson,
            submittedAt,
            submission.FocusLossCount,
            normalizedIp);
        await _attempts.Add(recreated, cancellationToken);
    }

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

    internal async Task<TakingSettings> ResolveSettings(
        QuizAggregate quiz,
        CancellationToken cancellationToken)
    {
        var global = await _takingPreferences.Load(cancellationToken);
        return TakingSettings.Resolve(quiz, global);
    }

    private async Task<QuizAggregate> LoadQuiz(string code, CancellationToken cancellationToken)
    {
        var normalized = QuizCode.TryNormalize(code)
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
