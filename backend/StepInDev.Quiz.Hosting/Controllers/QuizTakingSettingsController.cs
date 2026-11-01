using Microsoft.AspNetCore.Mvc;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.Controllers;

[ApiController]
[Route("api/quizzes")]
public sealed class QuizTakingSettingsController : ControllerBase
{
    private readonly IQuizAttemptService _attempts;

    public QuizTakingSettingsController(IQuizAttemptService attempts)
    {
        _attempts = attempts;
    }

    [HttpGet("{code}/taking")]
    public async Task<ActionResult<TakingSettingsResponse>> GetTaking(
        string code,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return Ok(await _attempts.GetTakingSettings(code, cancellationToken));
    }

    [HttpPost("{code}/attempts")]
    public async Task<ActionResult<CreateAttemptResponse>> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _attempts.CreateAttempt(code, request, cancellationToken));
    }
}
