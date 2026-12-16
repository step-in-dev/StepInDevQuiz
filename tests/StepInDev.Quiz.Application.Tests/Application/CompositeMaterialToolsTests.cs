using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CompositeMaterialToolsTests
{
    [Test]
    public async Task BuiltInOnly_ListReadAndGrepUseVirtualFolder()
    {
        var tools = new MaterialFolderTools([MaterialSelection.BuiltIn("stepindev")]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);
        var read = await tools.ExecuteAsync(
            "read_file",
            """{"path":"StepInDev/Основы Python.txt","limit":2}""",
            CancellationToken.None);
        var grep = await tools.ExecuteAsync(
            "grep",
            """{"pattern":"Python","path":"StepInDev/Основы Python.txt"}""",
            CancellationToken.None);
        var folded = await tools.ExecuteAsync("list_files", """{"path":"Программы по инф-ке РБ 2026-2027"}""", CancellationToken.None);

        Assert.That(listed, Does.Contain("StepInDev/Основы Python.txt"));
        Assert.That(listed.Split('\n'), Has.Length.EqualTo(6));
        Assert.That(read, Does.Contain("StepInDev/Основы Python.txt lines 1-2"));
        Assert.That(grep, Does.Contain("StepInDev/Основы Python.txt:"));
        Assert.That(folded, Does.Contain("Path is not a directory"));
        Assert.That(tools.TryBuildInlineFileList(), Does.Contain("StepInDev/Основы Python.txt"));
    }

    [Test]
    public async Task ProgramsRbPack_MountsUnderHyphenatedFolderName()
    {
        var tools = new MaterialFolderTools([MaterialSelection.BuiltIn("programs-rb")]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);

        Assert.That(listed, Does.Contain("Программы по инф-ке РБ 2026-2027/6-9 классы.txt"));
        Assert.That(listed.Split('\n'), Has.Length.EqualTo(3));
    }

    [Test]
    public async Task CustomFolderPlusBuiltIn_MountsFolderUnderItsName()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "урок про дроби\n");
        var tools = new MaterialFolderTools(
        [
            MaterialSelection.BuiltIn("stepindev"),
            MaterialSelection.Folder(folder.Path)
        ]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);
        var read = await tools.ExecuteAsync(
            "read_file",
            $"{{\"path\":\"{Path.GetFileName(folder.Path)}/notes.md\"}}",
            CancellationToken.None);

        Assert.That(listed, Does.Contain($"StepInDev/Основы Python.txt"));
        Assert.That(listed, Does.Contain($"{Path.GetFileName(folder.Path)}/notes.md"));
        Assert.That(read, Does.Contain("урок про дроби"));
    }

    [Test]
    public async Task SoleCustomFolder_MountsAtRootWithPlainRelativePaths()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "plain root\n");
        var tools = new MaterialFolderTools([MaterialSelection.Folder(folder.Path)]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);

        Assert.That(listed, Is.EqualTo("notes.md"));
    }

    [Test]
    public async Task ListFiles_OnCustomFileMount_ReportsNotADirectory()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "plain root\n");
        var tools = new MaterialFolderTools([MaterialSelection.File(folder.File("notes.md"))]);

        var listed = await tools.ExecuteAsync("list_files", """{"path":"notes.md"}""", CancellationToken.None);
        var read = await tools.ExecuteAsync("read_file", """{"path":"notes.md"}""", CancellationToken.None);

        Assert.That(listed, Does.Contain("Path is not a directory"));
        Assert.That(read, Does.Contain("plain root"));
    }

    [Test]
    public async Task CustomFiles_MountAtRootAndDisambiguateDuplicateNames()
    {
        using var first = new TempDirectory();
        using var second = new TempDirectory();
        await File.WriteAllTextAsync(first.File("notes.md"), "first notes\n");
        await File.WriteAllTextAsync(second.File("notes.md"), "second notes\n");
        var tools = new MaterialFolderTools(
        [
            MaterialSelection.File(first.File("notes.md")),
            MaterialSelection.File(second.File("notes.md"))
        ]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);
        var readSecond = await tools.ExecuteAsync(
            "read_file",
            """{"path":"notes (2).md"}""",
            CancellationToken.None);

        Assert.That(listed, Does.Contain("notes.md"));
        Assert.That(listed, Does.Contain("notes (2).md"));
        Assert.That(readSecond, Does.Contain("second notes"));
    }

    [Test]
    public async Task GrepGlob_MatchesDisambiguatedFileByVirtualNameOnly()
    {
        using var first = new TempDirectory();
        using var second = new TempDirectory();
        await File.WriteAllTextAsync(first.File("notes.md"), "needle first\n");
        await File.WriteAllTextAsync(second.File("notes.md"), "needle second\n");
        var tools = new MaterialFolderTools(
        [
            MaterialSelection.File(first.File("notes.md")),
            MaterialSelection.File(second.File("notes.md"))
        ]);

        var grep = await tools.ExecuteAsync(
            "grep",
            """{"pattern":"needle","glob":"notes.md"}""",
            CancellationToken.None);

        Assert.That(grep, Does.Contain("notes.md:"));
        Assert.That(grep, Does.Not.Contain("notes (2).md"));
    }

    [Test]
    public async Task ListFiles_MoreThan500Files_ReportsTruncation()
    {
        using var folder = new TempDirectory();
        for (var i = 0; i <= 500; i++)
        {
            await File.WriteAllTextAsync(folder.File($"f{i:000}.txt"), "x\n");
        }

        var tools = new MaterialFolderTools([MaterialSelection.Folder(folder.Path)]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);

        Assert.That(listed, Does.Contain("(truncated at 500 files)"));
        Assert.That(listed.Split('\n'), Has.Length.EqualTo(501));
    }

    [Test]
    public async Task ReadFile_BackslashRootedPath_RejectedAsNotRelative()
    {
        var tools = new MaterialFolderTools([MaterialSelection.BuiltIn("stepindev")]);

        var read = await tools.ExecuteAsync(
            "read_file",
            """{"path":"\\StepInDev\\Основы Python.txt"}""",
            CancellationToken.None);

        Assert.That(read, Does.Contain("Path must be relative to the materials folder."));
    }

    [Test]
    public async Task FolderMount_PathWithDotSegment_UsesRealFolderName()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "plain root\n");
        var tools = new MaterialFolderTools(
        [
            MaterialSelection.BuiltIn("stepindev"),
            MaterialSelection.Folder(folder.Path + "/.")
        ]);

        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);

        Assert.That(listed, Does.Contain($"{Path.GetFileName(folder.Path)}/notes.md"));
        Assert.That(listed, Does.Not.Contain("Материалы/notes.md"));
    }

    [Test]
    public async Task Tools_RejectTraversalAcrossVirtualRoots()
    {
        var tools = new MaterialFolderTools([MaterialSelection.BuiltIn("stepindev")]);

        var escaped = await tools.ExecuteAsync(
            "read_file",
            """{"path":"StepInDev/../secret.txt"}""",
            CancellationToken.None);
        var rooted = await tools.ExecuteAsync(
            "read_file",
            """{"path":"/etc/passwd"}""",
            CancellationToken.None);
        var grepEscaped = await tools.ExecuteAsync(
            "grep",
            """{"pattern":"Python","path":"../outside.txt"}""",
            CancellationToken.None);

        Assert.That(escaped, Does.Contain("outside"));
        Assert.That(rooted, Does.Contain("relative"));
        Assert.That(grepEscaped, Does.Contain("outside"));
    }

    [Test]
    public async Task MultipleFolders_CombineRootAgentsInOrderAndHideThem()
    {
        using var first = new TempDirectory();
        using var second = new TempDirectory();
        await File.WriteAllTextAsync(first.File("AGENTS.md"), "First folder rules.\n");
        await File.WriteAllTextAsync(first.File("a.md"), "alpha\n");
        await File.WriteAllTextAsync(second.File("AGENTS.md"), "Second folder rules.\n");
        await File.WriteAllTextAsync(second.File("b.md"), "beta\n");
        Directory.CreateDirectory(second.File("sub"));
        await File.WriteAllTextAsync(Path.Combine(second.Path, "sub", "AGENTS.md"), "Nested rules.\n");
        var tools = new MaterialFolderTools(
        [
            MaterialSelection.Folder(first.Path),
            MaterialSelection.Folder(second.Path)
        ]);

        var combined = tools.ReadRootAgentsFile();
        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);
        var readCombined = await tools.ExecuteAsync(
            "read_file",
            $"{{\"path\":\"{Path.GetFileName(first.Path)}/AGENTS.md\"}}",
            CancellationToken.None);

        Assert.That(combined, Is.EqualTo("First folder rules.\n\nSecond folder rules."));
        Assert.That(listed, Does.Contain($"{Path.GetFileName(second.Path)}/sub/AGENTS.md"));
        Assert.That(listed.Split('\n'), Does.Not.Contain($"{Path.GetFileName(first.Path)}/AGENTS.md"));
        Assert.That(listed.Split('\n'), Does.Not.Contain($"{Path.GetFileName(second.Path)}/AGENTS.md"));
        Assert.That(readCombined, Does.Contain("File not found"));
    }

    [Test]
    public void MultipleFolders_CombinedAgentsOverBudget_Throws()
    {
        using var first = new TempDirectory();
        using var second = new TempDirectory();
        var chunk = new string('x', MaterialFolderTools.MaxAgentsFileBytes / 2 + 16);
        File.WriteAllText(first.File("AGENTS.md"), chunk);
        File.WriteAllText(second.File("AGENTS.md"), chunk);
        var tools = new MaterialFolderTools(
        [
            MaterialSelection.Folder(first.Path),
            MaterialSelection.Folder(second.Path)
        ]);

        var ex = Assert.Throws<QuizGenerationException>(() => tools.ReadRootAgentsFile());

        Assert.That(ex!.Message, Does.Contain("AGENTS.md"));
        Assert.That(ex.Message, Does.Contain("32 КБ"));
    }

    [Test]
    public void MissingOrBinarySelections_ThrowRussianGenerationException()
    {
        var missingFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var exFolder = Assert.Throws<QuizGenerationException>(() =>
            new MaterialFolderTools([MaterialSelection.Folder(missingFolder)]));
        Assert.That(exFolder!.Message, Does.Contain("Папка с материалами не найдена"));

        var exFile = Assert.Throws<QuizGenerationException>(() =>
            new MaterialFolderTools([MaterialSelection.File(missingFolder + ".txt")]));
        Assert.That(exFile!.Message, Does.Contain("Файл с материалами не найден"));

        var exPack = Assert.Throws<QuizGenerationException>(() =>
            new MaterialFolderTools([MaterialSelection.BuiltIn("unknown-pack")]));
        Assert.That(exPack!.Message, Does.Contain("Встроенный материал"));

        using var folder = new TempDirectory();
        File.WriteAllText(folder.File("book.pdf"), "%PDF-1.4");
        var exPdf = Assert.Throws<QuizGenerationException>(() =>
            new MaterialFolderTools([MaterialSelection.File(folder.File("book.pdf"))]));
        Assert.That(exPdf!.Message, Does.Contain("не является текстовым"));
    }
}
