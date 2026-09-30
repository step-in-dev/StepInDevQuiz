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

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<QuizSummary>>> List(CancellationToken cancellationToken)
    {
        return Ok(await _taking.List(cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StudentTestDocument>> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _taking.GetStudentDocument(id, cancellationToken));
    }

    [HttpPost("{id:guid}/submit")]
    public async Task<ActionResult<QuizGrade>> Submit(
        Guid id,
        QuizSubmission submission,
        CancellationToken cancellationToken)
    {
        return Ok(await _taking.Grade(id, submission, cancellationToken));
    }
}
