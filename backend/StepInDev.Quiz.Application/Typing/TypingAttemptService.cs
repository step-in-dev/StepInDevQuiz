using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingAttemptService : ITypingAttemptService
{
    private const string AlreadySubmittedMessage = "Попытка уже отправлена.";

    private readonly ITypingTextRepository _texts;
    private readonly ITypingAttemptRepository _attempts;
    private readonly ITypingRunRepository _runs;
    private readonly IBuiltInTypingTexts _builtIn;
    private readonly TimeProvider _timeProvider;

    public TypingAttemptService(
        ITypingTextRepository texts,
        ITypingAttemptRepository attempts,
        ITypingRunRepository runs,
        IBuiltInTypingTexts builtIn,
        TimeProvider timeProvider)
    {
        _texts = texts;
        _attempts = attempts;
        _runs = runs;
        _builtIn = builtIn;
        _timeProvider = timeProvider;
    }

    public async Task<TypingTakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw TypingTextNotFoundException.ForCode(code);

        if (normalized.Length == JoinCode.BuiltInLength)
        {
            return _builtIn.TryGetByCode(normalized, out _)
                ? new TypingTakingSettingsResponse(Practice: true)
                : throw TypingTextNotFoundException.ForCode(normalized);
        }

        var text = await _texts.GetByCode(normalized, cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
        return new TypingTakingSettingsResponse(Practice: text.Mode == TypingMode.Practice);
    }

    public async Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        TypingTextChecks.EnsureReady(text);

        var fullName = QuizAttemptService.NormalizeFullName(request.FullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");

        var openedAt = _timeProvider.GetUtcNow();
        var normalizedBody = TypingTextNormalizer.NormalizeSpaces(text.Body);
        var attempt = TypingAttempt.Open(
            text.Id,
            fullName,
            openedAt,
            totalChars: normalizedBody.Length,
            clientIpAddress: QuizAttemptService.NormalizeClientIpAddress(clientIpAddress));
        attempt.AssignRun((await _runs.EnsureActiveRun(text.Id, openedAt, cancellationToken)).Id);
        await _attempts.Add(attempt, cancellationToken);
        return new CreateAttemptResponse(attempt.Id, attempt.OpenedAt);
    }

    public async Task SaveProgress(
        string code,
        TypingProgressRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        var attempt = await TypingTextChecks.RequireAttemptForText(
            _attempts,
            text.Id,
            request.AttemptId,
            cancellationToken);
        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException(AlreadySubmittedMessage);
        }

        if (request.TotalChars <= 0 || request.TypedChars < 0 || request.TypedChars > request.TotalChars)
        {
            throw new QuizAttemptInvalidException("Некорректный прогресс печати.");
        }

        var now = _timeProvider.GetUtcNow();
        var normalizedIp = QuizAttemptService.NormalizeClientIpAddress(clientIpAddress);
        attempt.SaveProgress(request.TypedChars, request.TotalChars, now, normalizedIp);
        var saved = await _attempts.TryUpdateProgressIfOpened(
            attempt.Id,
            attempt.TypedChars!.Value,
            attempt.TotalChars!.Value,
            now,
            attempt.ClientIpAddress,
            cancellationToken);
        if (!saved)
        {
            throw new QuizAttemptConflictException(AlreadySubmittedMessage);
        }
    }

    public async Task<TypingSubmitResponse> Submit(
        string code,
        TypingSubmitRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.AttemptId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        var text = await RequireControlText(code, cancellationToken);
        ValidateSubmitRequest(request);
        var submittedAt = _timeProvider.GetUtcNow();
        var normalizedIp = QuizAttemptService.NormalizeClientIpAddress(clientIpAddress);
        var clampedElapsedMs = Math.Min(request.ElapsedMs, TypingAttempt.MaxElapsedMs);
        var submissionData = new TypingAttemptSubmissionData(
            clampedElapsedMs,
            request.TotalKeystrokes,
            request.CorrectKeystrokes,
            request.ErrorCount,
            request.WeakChars,
            submittedAt,
            normalizedIp);

        var attempt = await _attempts.GetById(request.AttemptId, cancellationToken);
        if (attempt is not null)
        {
            if (attempt.TypingTextId != text.Id)
            {
                throw new QuizAttemptInvalidException("Попытка относится к другому тексту.");
            }

            if (attempt.Status == QuizAttemptStatus.Submitted)
            {
                throw new QuizAttemptConflictException(AlreadySubmittedMessage);
            }

            var weakChars = attempt.Submit(submissionData);
            var saved = await _attempts.TrySubmitIfOpened(attempt, cancellationToken);
            if (!saved)
            {
                throw new QuizAttemptConflictException(AlreadySubmittedMessage);
            }

            return ToSubmitResponse(attempt, weakChars);
        }

        // Attempt was deleted while the student was typing: recreate and submit
        // with the same id when FullName is available so the result is not lost.
        var fullName = QuizAttemptService.NormalizeFullName(request.FullName)
            ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        var bodyLength = TypingTextNormalizer.NormalizeSpaces(text.Body).Length;
        var recreated = TypingAttempt.Open(
            text.Id,
            fullName,
            submittedAt,
            totalChars: bodyLength > 0 ? bodyLength : null,
            id: request.AttemptId,
            clientIpAddress: normalizedIp);
        recreated.AssignRun((await _runs.EnsureActiveRun(text.Id, submittedAt, cancellationToken)).Id);
        var recreatedWeakChars = recreated.Submit(submissionData);
        await _attempts.Add(recreated, cancellationToken);
        return ToSubmitResponse(recreated, recreatedWeakChars);
    }

    public async Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        var rows = await _attempts.ListByTextId(typingTextId, runId, cancellationToken);
        return rows
            .Select(row => new TypingAttemptSummary(
                row.Id,
                row.FullName,
                row.Status,
                row.OpenedAt,
                row.SubmittedAt,
                row.ProgressUpdatedAt,
                row.TypedChars,
                row.TotalChars,
                row.ElapsedMs,
                row.ErrorCount,
                row.Cpm,
                row.Accuracy,
                row.WeakChars,
                row.ClientIpAddress,
                row.ClientHostName,
                row.RunId))
            .ToList();
    }

    public async Task RenameAttempt(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        var normalized = QuizAttemptService.NormalizeFullName(fullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");
        var updated = await _attempts.TryUpdateFullName(attemptId, normalized, cancellationToken);
        if (!updated)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }
    }

    public async Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteById(attemptId, cancellationToken);

    public async Task<int> DeleteAttempts(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken = default) =>
        await _attempts.DeleteByIds(AttemptIdList.NormalizeOrThrow(attemptIds), cancellationToken);

    public async Task DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteByTextId(typingTextId, cancellationToken);

    private async Task<TypingText> RequireControlText(string code, CancellationToken cancellationToken)
    {
        var normalized = JoinCode.TryNormalizeUserCode(code);
        if (normalized is null)
        {
            var maybeBuiltIn = JoinCode.TryNormalize(code);
            if (maybeBuiltIn is { Length: JoinCode.BuiltInLength } && _builtIn.TryGetByCode(maybeBuiltIn, out _))
            {
                throw new QuizAttemptInvalidException("Для встроенных текстов сбор результатов недоступен.");
            }

            throw TypingTextNotFoundException.ForCode(code);
        }

        var text = await _texts.GetByCode(normalized, cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
        if (text.Mode != TypingMode.Control)
        {
            throw new QuizAttemptInvalidException("В режиме «Практика» результаты не собираются.");
        }

        return text;
    }

    private static TypingSubmitResponse ToSubmitResponse(
        TypingAttempt attempt,
        IReadOnlyList<string> weakChars) =>
        new(
            attempt.Cpm!.Value,
            attempt.Accuracy!.Value,
            attempt.ErrorCount!.Value,
            attempt.ElapsedMs!.Value,
            weakChars);

    private static void ValidateSubmitRequest(TypingSubmitRequest request)
    {
        if (request.ElapsedMs < 0)
        {
            throw new QuizAttemptInvalidException("Некорректное время прохождения.");
        }

        if (request.CorrectKeystrokes < 0
            || request.TotalKeystrokes < request.CorrectKeystrokes
            || request.ErrorCount < 0)
        {
            throw new QuizAttemptInvalidException("Некорректные показатели печати.");
        }
    }
}
