using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Hosting.StudentHost;

namespace StepInDev.Quiz.Hosting.Controllers;

#pragma warning disable S6960 // Tiny HTML host with related student entry pages.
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
    public IActionResult Index()
    {
        return Content(StudentPages.Index(PlayerScriptVersion()), "text/html; charset=utf-8");
    }

    [HttpPost("join")]
    public async Task<IActionResult> Join([FromForm] string? code, CancellationToken cancellationToken)
    {
        var entered = code?.Trim() ?? string.Empty;
        var normalized = QuizCode.TryNormalize(entered);
        if (normalized is null)
        {
            return Content(
                StudentPages.Index(PlayerScriptVersion(), "Введите код из 6 символов.", entered),
                "text/html; charset=utf-8");
        }

        if (!await _taking.ExistsByCode(normalized, cancellationToken))
        {
            return Content(
                StudentPages.Index(PlayerScriptVersion(), "Тест с таким кодом не найден.", normalized),
                "text/html; charset=utf-8");
        }

        return Redirect($"/take/{normalized}");
    }

    [HttpGet("take/{code}")]
    public IActionResult Take(string code)
    {
        var normalized = QuizCode.TryNormalize(code);
        if (normalized is null)
        {
            return Content(
                StudentPages.Index(PlayerScriptVersion(), "Введите код из 6 символов.", code?.Trim()),
                "text/html; charset=utf-8");
        }

        return Content(StudentPages.Take(normalized, PlayerScriptVersion()), "text/html; charset=utf-8");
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
