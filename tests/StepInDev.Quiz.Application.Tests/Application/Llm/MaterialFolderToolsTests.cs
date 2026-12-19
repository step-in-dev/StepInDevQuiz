using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Tests.Support;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class MaterialFolderToolsTests
{
    [Test]
    public async Task ListFiles_ReturnsRelativeTextFiles()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "syllabus.md"), "# Fractions\n");
        Directory.CreateDirectory(Path.Combine(folder.Path, "unit1"));
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "unit1", "notes.txt"), "Equivalent fractions\n");

        var tools = new MaterialFolderTools(folder.Path);
        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);

        Assert.That(listed, Does.Contain("syllabus.md"));
        Assert.That(listed, Does.Contain("unit1/notes.txt"));
    }

    [Test]
    public async Task ListFiles_SkipsPdfGitAndBinaryFiles()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "keep.md"), "keep");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "handout.pdf"), "%PDF-1.4 syllabus");
        Directory.CreateDirectory(Path.Combine(folder.Path, ".git"));
        await File.WriteAllTextAsync(Path.Combine(folder.Path, ".git", "notes.md"), "hidden");
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "binary.txt"), [0x68, 0x00, 0x69]);

        var listed = await new MaterialFolderTools(folder.Path).ExecuteAsync("list_files", "{}", CancellationToken.None);

        Assert.That(listed, Does.Contain("keep.md"));
        Assert.That(listed, Does.Not.Contain("handout.pdf"));
        Assert.That(listed, Does.Not.Contain(".git"));
        Assert.That(listed, Does.Not.Contain("binary.txt"));
    }

    [Test]
    public async Task Tools_HideRootAgentsFileAndKeepNestedCopy()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(folder.Path, "AGENTS.md"),
            "Avoid asking which colour fill(0, 80, 255) produces.\n");
        Directory.CreateDirectory(Path.Combine(folder.Path, "unit1"));
        await File.WriteAllTextAsync(
            Path.Combine(folder.Path, "unit1", "AGENTS.md"),
            "Nested fill(0, 80, 255) note.\n");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "keep.md"), "keep");

        var tools = new MaterialFolderTools(folder.Path);
        var listed = await tools.ExecuteAsync("list_files", "{}", CancellationToken.None);
        var grepRoot = await tools.ExecuteAsync(
            "grep",
            """{"pattern":"fill\\(0, 80, 255\\)"}""",
            CancellationToken.None);
        var grepDirect = await tools.ExecuteAsync(
            "grep",
            """{"pattern":"colour","path":"AGENTS.md"}""",
            CancellationToken.None);
        var readRoot = await tools.ExecuteAsync(
            "read_file",
            """{"path":"AGENTS.md"}""",
            CancellationToken.None);
        var readNested = await tools.ExecuteAsync(
            "read_file",
            """{"path":"unit1/AGENTS.md"}""",
            CancellationToken.None);

        Assert.That(listed, Does.Contain("keep.md"));
        Assert.That(listed, Does.Contain("unit1/AGENTS.md"));
        Assert.That(listed.Split('\n'), Does.Not.Contain("AGENTS.md"));
        Assert.That(grepRoot, Does.Contain("unit1/AGENTS.md"));
        Assert.That(grepRoot, Does.Not.Contain("Avoid asking"));
        Assert.That(grepDirect, Does.Contain("File not found"));
        Assert.That(grepDirect, Does.Not.Contain("colour"));
        Assert.That(readRoot, Does.Contain("File not found"));
        Assert.That(readRoot, Does.Not.Contain("Avoid asking"));
        Assert.That(readNested, Does.Contain("Nested fill(0, 80, 255) note."));
        Assert.That(tools.ReadRootAgentsFile(), Does.Contain("Avoid asking which colour fill(0, 80, 255) produces."));
    }

    [Test]
    public async Task Grep_FindsMatchingLines()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(folder.Path, "syllabus.md"),
            "Week 1: place value\nWeek 2: equivalent fractions\nWeek 3: decimals\n");

        var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
            "grep",
            """{"pattern":"fraction","case_insensitive":true}""",
            CancellationToken.None);

        Assert.That(result, Does.Contain("syllabus.md:2:20:Week 2: equivalent fractions"));
        Assert.That(result, Does.Not.Contain("place value"));
    }

    [Test]
    public async Task Grep_ClipsLongLineAroundMatch()
    {
        using var folder = new TempDirectory();
        var line = new string('a', 200) + "MATCH" + new string('b', 200);
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "notes.txt"), line + "\n");

        var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
            "grep",
            """{"pattern":"MATCH"}""",
            CancellationToken.None);

        Assert.That(result, Does.StartWith("notes.txt:1:201:"));
        Assert.That(result, Does.Contain("MATCH"));
        Assert.That(result, Does.Contain("…"));
        Assert.That(result, Does.Not.Contain(line));
        Assert.That(result, Does.Not.Contain(new string('a', 200)));
    }

    [Test]
    public async Task Grep_FindsMatchPastReadFileByteCap()
    {
        using var folder = new TempDirectory();
        var path = Path.Combine(folder.Path, "textbook.txt");
        await using (var writer = new StreamWriter(path))
        {
            var filler = new string('x', 1024);
            var bytes = 0;
            while (bytes <= MaterialFolderTools.MaxReadBytes)
            {
                await writer.WriteLineAsync(filler);
                bytes += filler.Length + 1;
            }

            await writer.WriteLineAsync("late match: sampling frequency");
        }

        var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
            "grep",
            """{"pattern":"sampling frequency"}""",
            CancellationToken.None);

        Assert.That(result, Does.Contain("late match: sampling frequency"));
    }

    [Test]
    public async Task ReadFile_StartsAtColumnOnLongLine()
    {
        using var folder = new TempDirectory();
        var line = new string('a', 200) + "MATCH" + new string('b', 200);
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "notes.txt"), line + "\n");

        var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
            "read_file",
            """{"path":"notes.txt","offset":1,"column":201}""",
            CancellationToken.None);

        Assert.That(result, Does.Contain("notes.txt lines 1-1 from character 201"));
        Assert.That(result, Does.Contain("MATCH"));
        Assert.That(result, Does.Contain(new string('b', 200)));
        Assert.That(result, Does.Not.Contain(new string('a', 200)));
    }

    [Test]
    public async Task ReadFile_ShortensLineOverByteBudget()
    {
        using var folder = new TempDirectory();
        var line = new string('x', MaterialFolderTools.MaxReadBytes + 1024);
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "notes.txt"), line);

        var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
            "read_file",
            """{"path":"notes.txt"}""",
            CancellationToken.None);

        Assert.That(result, Does.Contain("…"));
        Assert.That(result, Does.Not.Contain("(empty range)"));
        Assert.That(result, Does.Contain("xxx"));
        Assert.That(result.Length, Is.LessThan(line.Length));
    }

    [Test]
    public async Task ReadFile_ReturnsRequestedLines()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(folder.Path, "notes.txt"),
            "one\ntwo\nthree\nfour\n");

        var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
            "read_file",
            """{"path":"notes.txt","offset":2,"limit":2}""",
            CancellationToken.None);

        Assert.That(result, Does.Contain("notes.txt lines 2-3"));
        Assert.That(result, Does.Contain("two"));
        Assert.That(result, Does.Contain("three"));
        Assert.That(result, Does.Not.Contain("four"));
    }

    [Test]
    public async Task ReadFile_RejectsPathTraversal()
    {
        using var folder = new TempDirectory();
        var secret = Path.Combine(Path.GetDirectoryName(folder.Path)!, "secret.md");
        await File.WriteAllTextAsync(secret, "do not read");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "ok.md"), "inside");

        try
        {
            var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
                "read_file",
                """{"path":"../secret.md"}""",
                CancellationToken.None);

            Assert.That(result, Does.Contain("outside"));
            Assert.That(result, Does.Not.Contain("do not read"));
        }
        finally
        {
            File.Delete(secret);
        }
    }

    [Test]
    public async Task Grep_RejectsPathTraversal()
    {
        using var folder = new TempDirectory();
        var secret = Path.Combine(Path.GetDirectoryName(folder.Path)!, "secret.md");
        await File.WriteAllTextAsync(secret, "classified fractions");

        try
        {
            var result = await new MaterialFolderTools(folder.Path).ExecuteAsync(
                "grep",
                """{"pattern":"classified","path":"../secret.md"}""",
                CancellationToken.None);

            Assert.That(result, Does.Contain("outside"));
            Assert.That(result, Does.Not.Contain("classified fractions"));
        }
        finally
        {
            File.Delete(secret);
        }
    }

    [Test]
    public async Task Execute_UnknownToolAndInvalidRegex_ReturnErrors()
    {
        using var folder = new TempDirectory();
        var tools = new MaterialFolderTools(folder.Path);

        var unknown = await tools.ExecuteAsync("delete_file", "{}", CancellationToken.None);
        var invalid = await tools.ExecuteAsync("grep", """{"pattern":"("}""", CancellationToken.None);

        Assert.That(unknown, Does.Contain("Unknown tool"));
        Assert.That(invalid, Does.Contain("Invalid regular expression"));
    }

    [Test]
    public async Task ReadFile_WhenPathIsDirectory_ReturnsDirectoryHint()
    {
        using var folder = new TempDirectory();
        Directory.CreateDirectory(Path.Combine(folder.Path, "unit1"));
        var tools = new MaterialFolderTools(folder.Path);

        var result = await tools.ExecuteAsync("read_file", """{"path":"unit1"}""", CancellationToken.None);

        Assert.That(result, Is.EqualTo("Path is a directory. Use list_files or pass a file path."));
    }

    [Test]
    public async Task TryBuildInlineFileList_ReturnsSortedRelativePathsAndExcludesRootAgentsFile()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "z.md"), "z");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "a.md"), "a");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "syllabus.md"), "syllabus");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "AGENTS.md"), "root teacher rules");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "handout.pdf"), "%PDF-1.4 syllabus");
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "binary.txt"), [0x68, 0x00, 0x69]);
        Directory.CreateDirectory(Path.Combine(folder.Path, "unit1"));
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "unit1", "notes.txt"), "notes");
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "unit1", "AGENTS.md"), "nested");

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(list, Is.EqualTo("a.md (1 lines)\nsyllabus.md (1 lines)\nunit1/AGENTS.md (1 lines)\nunit1/notes.txt (1 lines)\nz.md (1 lines)"));
    }

    [Test]
    public void TryBuildInlineFileList_ReturnsNullForEmptyFolder()
    {
        using var folder = new TempDirectory();

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(list, Is.Null);
    }

    [Test]
    public async Task TryBuildInlineFileList_ReturnsNullWhenFileCountExceedsInlineBudget()
    {
        using var folder = new TempDirectory();
        for (var index = 0; index <= MaterialFolderTools.MaxInlineFiles; index++)
        {
            await File.WriteAllTextAsync(Path.Combine(folder.Path, $"file{index:D3}.md"), "x");
        }

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(MaterialFolderTools.MaxInlineFiles, Is.EqualTo(100));
        Assert.That(list, Is.Null);
    }

    [Test]
    public async Task TryBuildInlineFileList_ReturnsNullWhenPathLengthExceedsInlineBudget()
    {
        using var folder = new TempDirectory();
        var baseName = new string('a', 80);
        for (var index = 0; index < 50; index++)
        {
            await File.WriteAllTextAsync(Path.Combine(folder.Path, $"{baseName}{index:D2}.md"), "x");
        }

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(list, Is.Null);
    }

    [Test]
    public void ReadFileToolDefinition_Mentions400LineLimit()
    {
        using var folder = new TempDirectory();
        var tools = new MaterialFolderTools(folder.Path);

        var readFile = tools.Tools.Single(tool => tool.Name == "read_file");

        Assert.That(readFile.Description, Does.Contain("up to 400 lines per call"));
        Assert.That(readFile.ParametersJsonSchema, Does.Contain("default and max: 400"));
        Assert.That(readFile.ParametersJsonSchema, Does.Contain("Omit or pass up to 400"));
    }

    [Test]
    public async Task TryBuildInlineFileList_ReturnsListAtMaxInlineFilesBoundary()
    {
        using var folder = new TempDirectory();
        for (var index = 0; index < MaterialFolderTools.MaxInlineFiles; index++)
        {
            await File.WriteAllTextAsync(Path.Combine(folder.Path, $"file{index:D3}.md"), "x");
        }

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(list, Is.Not.Null);
        Assert.That(list!.Split('\n'), Has.Length.EqualTo(MaterialFolderTools.MaxInlineFiles));
        Assert.That(list, Does.StartWith("file000.md (1 lines)\n"));
        Assert.That(list, Does.EndWith("\nfile099.md (1 lines)"));
    }

    [Test]
    public async Task TryBuildInlineFileList_CapsLineCountForFilesLargerThanReadBudget()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(folder.Path, "huge.txt"),
            new string('a', MaterialFolderTools.MaxReadBytes + 8));

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(list, Is.EqualTo($"huge.txt ({MaterialFolderTools.DefaultReadLineLimit + 1} lines)"));
    }

    [Test]
    public async Task TryBuildInlineFileList_ReturnsNullWhenOnlyRootAgentsFileExists()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "AGENTS.md"), "teacher rules");

        var list = new MaterialFolderTools(folder.Path).TryBuildInlineFileList();

        Assert.That(list, Is.Null);
    }
}
