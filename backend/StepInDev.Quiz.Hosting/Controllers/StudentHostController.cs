using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting.StudentHost;

namespace StepInDev.Quiz.Hosting.Controllers;

#pragma warning disable S6960 // Tiny HTML host with two related GET pages.
[Route("/")]
public sealed class StudentHostController : ControllerBase
{
    private readonly IQuizTakingService _taking;
    private readonly IWebHostEnvironment _environment;

    public StudentHostController(IQuizTakingService taking, IWebHostEnvironment environment)
    {
        _taking = taking;
        _environment = environment;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var quizzes = await _taking.List(cancellationToken);
        return Content(StudentPages.Index(quizzes), "text/html; charset=utf-8");
    }

    [HttpGet("take/{id:guid}")]
    public IActionResult Take(Guid id)
    {
        return Content(StudentPages.Take(id, PlayerScriptVersion()), "text/html; charset=utf-8");
    }

    private string PlayerScriptVersion()
    {
        var path = Path.Combine(_environment.ContentRootPath, "wwwroot", "player.iife.js");
        return System.IO.File.Exists(path)
            ? System.IO.File.GetLastWriteTimeUtc(path).Ticks.ToString(CultureInfo.InvariantCulture)
            : "0";
    }
}
#pragma warning restore S6960
