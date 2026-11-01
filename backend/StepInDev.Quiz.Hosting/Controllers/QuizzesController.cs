using Microsoft.AspNetCore.Mvc;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.Controllers;

[ApiController]
[Route("api/quizzes")]
public sealed class QuizzesController : ControllerBase
{
    private readonly IQuizTakingService _taking;

    public QuizzesController(IQuizTakingService taking)
    {
        _taking = taking;
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<StudentTestDocument>> Get(
        string code,
        [FromQuery] Guid? attemptId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return Ok(await _taking.GetStudentDocument(code, attemptId, cancellationToken));
    }

    [HttpGet("{code}/images/{imageId}")]
    public async Task<IActionResult> GetImage(
        string code,
        string imageId,
        CancellationToken cancellationToken)
    {
        var image = await _taking.GetImage(code, imageId, cancellationToken);
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(image.Data, image.ContentType);
    }

    [HttpPost("{code}/submit")]
    public async Task<ActionResult<QuizGrade>> Submit(
        string code,
        QuizSubmission submission,
        CancellationToken cancellationToken)
    {
        return Ok(await _taking.Grade(code, submission, ClientIp.From(HttpContext), cancellationToken));
    }
}
