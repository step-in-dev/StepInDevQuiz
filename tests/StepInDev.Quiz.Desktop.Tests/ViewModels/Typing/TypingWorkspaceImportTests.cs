using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingWorkspaceImportTests
{
    [Test]
    public async Task ImportTxt_EnglishMultiline_AutoDetectsEnAndNormalizes()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var path = Path.Combine(Path.GetTempPath(), $"typing-en-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "“Hello, world!”\r\nTyping practice\u00A0№ 1.");
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Language, Is.EqualTo(TypingLanguage.En));
        Assert.That(created.Body, Is.EqualTo("\"Hello, world!\" Typing practice # 1."));
        Assert.That(host.Notifier.Successes, Does.Contain("Текст импортирован и подготовлен для клавиатуры (EN)"));
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).IsReady, Is.True);
    }

    [Test]
    public async Task ImportTxt_Belarusian_AutoDetectsBeAndNormalizesApostrophe()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var path = Path.Combine(Path.GetTempPath(), $"typing-be-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "Прывітанне, сям’я!\nДобрага дня ўсім.");
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Language, Is.EqualTo(TypingLanguage.Be));
        Assert.That(created.Body, Is.EqualTo("Прывітанне, сям'я! Добрага дня ўсім."));
        Assert.That(host.Notifier.Successes, Does.Contain("Текст импортирован и подготовлен для клавиатуры (BE)"));
    }

    [Test]
    public async Task ImportTxt_OverLimitBeforeNormalize_SucceedsIfNormalizedFits()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var path = Path.Combine(Path.GetTempPath(), $"typing-fit-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, new string('а', TypingLimits.MaxBodyLength) + "\r\n   \r\n");
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Body.Length, Is.EqualTo(TypingLimits.MaxBodyLength));
        Assert.That(host.Notifier.Errors, Is.Empty);
    }

    [Test]
    public async Task ImportTxt_StillOverLimitAfterNormalize_ReportsError()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var path = Path.Combine(Path.GetTempPath(), $"typing-big-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, new string('а', TypingLimits.MaxBodyLength + 1));
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.That(host.TypingTexts.Items, Is.Empty);
        Assert.That(host.Notifier.Errors, Does.Contain("Текст не должен превышать 4000 символов."));
    }

    [Test]
    public async Task ImportTxt_WithRemainingOffLayoutChars_DoesNotClaimReadyInToast()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var path = Path.Combine(Path.GetTempPath(), $"typing-warn-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "Первая строка\nпишите на @ почту.");
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.That(
            host.Notifier.Successes,
            Does.Contain("Текст импортирован (RU) — в тексте есть символы вне раскладки"));
        Assert.That(
            host.Notifier.Successes.Any(message => message.Contains("подготовлен для клавиатуры", StringComparison.Ordinal)),
            Is.False);
    }
}
