using Microsoft.AspNetCore.Mvc;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting.StudentHost;

namespace StepInDev.Quiz.Hosting.Controllers;

public sealed class StudentHostController : ControllerBase
{
    private readonly IQuizTakingService _taking;

    public StudentHostController(IQuizTakingService taking)
    {
        _taking = taking;
    }

    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var quizzes = await _taking.List(cancellationToken);
        return Content(StudentPages.Index(quizzes), "text/html; charset=utf-8");
    }

    [HttpGet("/take/{id:guid}")]
    public IActionResult Take(Guid id)
    {
        return Content(StudentPages.Take(id), "text/html; charset=utf-8");
    }
}
