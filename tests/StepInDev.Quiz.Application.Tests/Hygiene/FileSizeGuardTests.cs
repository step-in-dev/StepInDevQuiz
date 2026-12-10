using System.Text.Json;

namespace StepInDev.Quiz.Application.Tests.Hygiene;

[TestFixture]
public sealed class FileSizeGuardTests
{
    private const int ProductionLineCap = 500;
    private const int TestLineCap = 600;
    private const string PlayerPrefix = "frontend/stepindev-quiz-player/";
    private const string SplitGuidance =
        "Split into focused collaborators or scenario test files instead of raising limits or adding entries to file-size-baseline.json.";

    private static readonly string[] ScannedRootPrefixes =
    [
        "backend/",
        "desktop/",
        "frontend/stepindev-quiz-player/src/",
        "frontend/stepindev-quiz-player/scripts/",
        "tests/",
        "tools/",
    ];

    private static readonly HashSet<string> SkipDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin",
        "obj",
        "Migrations",
        "dist",
        "node_modules",
        ".git",
    };

    private static readonly HashSet<string> ScannedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs",
        ".axaml",
        ".ts",
        ".css",
        ".py",
        ".mjs",
    };

    [Test]
    public void Source_files_do_not_exceed_line_budgets()
    {
        var repoRoot = FindRepoRoot();
        var baseline = LoadBaselineMap(repoRoot);
        var violations = new List<string>();
        foreach (var file in EnumerateSourceFiles(repoRoot))
        {
            int limit = baseline.TryGetValue(file.RelativePath, out int ceiling)
                ? ceiling
                : DefaultLineCap(file.RelativePath);
            if (file.LineCount > limit)
            {
                violations.Add($"{file.RelativePath}: {file.LineCount} lines (limit {limit})");
            }
        }

        Assert.That(
            violations,
            Is.Empty,
            () => SplitGuidance + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    [Test]
    public void Baseline_has_no_stale_or_redundant_entries()
    {
        var repoRoot = FindRepoRoot();
        var entries = LoadBaselineEntries(repoRoot);
        var stale = new List<string>();
        foreach (var entry in entries)
        {
            var fullPath = Path.Combine(repoRoot, entry.Path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath) || !IsScannedPath(entry.Path))
            {
                stale.Add($"{entry.Path}: delete — file is missing or outside scanned roots/extensions");
                continue;
            }

            int actual = CountLines(fullPath);
            if (actual <= DefaultLineCap(entry.Path))
            {
                var extra = entry.Path.StartsWith(PlayerPrefix, StringComparison.Ordinal)
                    ? " (and biome.json)"
                    : string.Empty;
                stale.Add(
                    $"{entry.Path}: delete from file-size-baseline.json{extra} — {actual} lines is within the default cap");
            }
        }

        Assert.That(
            stale,
            Is.Empty,
            () => "Remove these entries from file-size-baseline.json:" + Environment.NewLine
                + string.Join(Environment.NewLine, stale));
    }

    [Test]
    public void Baseline_entries_are_sorted_normalized_and_above_default_cap()
    {
        var repoRoot = FindRepoRoot();
        var entries = LoadBaselineEntries(repoRoot);
        var problems = new List<string>();
        string? previous = null;
        foreach (var entry in entries)
        {
            if (entry.Path.Contains('\\', StringComparison.Ordinal)
                || entry.Path.StartsWith("./", StringComparison.Ordinal)
                || entry.Path.StartsWith('/'))
            {
                problems.Add($"{entry.Path}: use a repo-relative forward-slash path");
            }

            if (previous is not null
                && StringComparer.Ordinal.Compare(previous, entry.Path) >= 0)
            {
                problems.Add($"{entry.Path}: keys must be strictly sorted with StringComparer.Ordinal (after {previous})");
            }

            if (entry.Ceiling <= DefaultLineCap(entry.Path))
            {
                problems.Add(
                    $"{entry.Path}: ceiling {entry.Ceiling} must be greater than default cap {DefaultLineCap(entry.Path)}");
            }

            previous = entry.Path;
        }

        Assert.That(
            problems,
            Is.Empty,
            () => string.Join(Environment.NewLine, problems));
    }

    [Test]
    public void Biome_file_size_overrides_match_baseline()
    {
        var repoRoot = FindRepoRoot();
        var expected = LoadBaselineMap(repoRoot)
            .Where(pair => pair.Key.StartsWith(PlayerPrefix, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var problems = new List<string>();
        var actual = LoadBiomeFileSizeOverrides(repoRoot, problems);
        foreach (var pair in expected)
        {
            if (!actual.TryGetValue(pair.Key, out int maxLines))
            {
                problems.Add($"{pair.Key}: missing biome.json override (expected maxLines {pair.Value})");
            }
            else if (maxLines != pair.Value)
            {
                problems.Add($"{pair.Key}: biome maxLines {maxLines} vs baseline {pair.Value}");
            }
        }

        foreach (var pair in actual)
        {
            if (!expected.ContainsKey(pair.Key))
            {
                problems.Add($"{pair.Key}: biome.json override {pair.Value} has no file-size-baseline.json entry");
            }
        }

        Assert.That(
            problems,
            Is.Empty,
            () => "Keep biome.json per-file noExcessiveLinesPerFile overrides 1:1 with frontend entries in file-size-baseline.json."
                + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    private static bool IsTestFile(string relativePath) =>
        relativePath.StartsWith("tests/", StringComparison.Ordinal)
        || relativePath.EndsWith(".spec.ts", StringComparison.Ordinal);

    private static int DefaultLineCap(string relativePath) =>
        IsTestFile(relativePath) ? TestLineCap : ProductionLineCap;

    private static string FindRepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "StepInDev.Quiz.sln")))
                {
                    return dir.FullName;
                }
            }
        }

        Assert.Fail(
            "Could not find StepInDev.Quiz.sln by walking up from AppContext.BaseDirectory or the current directory.");
        return string.Empty;
    }

    private static List<SourceFile> EnumerateSourceFiles(string repoRoot)
    {
        var files = new List<SourceFile>();
        foreach (var prefix in ScannedRootPrefixes)
        {
            var root = Path.Combine(repoRoot, prefix.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(root))
            {
                continue;
            }

            CollectSourceFilesUnderRoot(repoRoot, root, files);
        }

        return files;
    }

    private static void CollectSourceFilesUnderRoot(string repoRoot, string root, List<SourceFile> files)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var directory = stack.Pop();
            foreach (var sub in Directory.EnumerateDirectories(directory))
            {
                if (!SkipDirectoryNames.Contains(Path.GetFileName(sub)))
                {
                    stack.Push(sub);
                }
            }

            foreach (var fullPath in Directory.EnumerateFiles(directory))
            {
                if (!ScannedExtensions.Contains(Path.GetExtension(fullPath)))
                {
                    continue;
                }

                var relativePath = ToRelativePath(repoRoot, fullPath);
                files.Add(new SourceFile(relativePath, CountLines(fullPath)));
            }
        }
    }

    private static string ToRelativePath(string repoRoot, string fullPath) =>
        Path.GetRelativePath(repoRoot, fullPath).Replace('\\', '/');

    private static int CountLines(string fullPath) => File.ReadLines(fullPath).Count();

    private static bool IsScannedPath(string relativePath)
    {
        if (relativePath.Split('/').Any(SkipDirectoryNames.Contains))
        {
            return false;
        }

        if (!ScannedExtensions.Contains(Path.GetExtension(relativePath)))
        {
            return false;
        }

        return ScannedRootPrefixes.Any(prefix => relativePath.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static Dictionary<string, int> LoadBaselineMap(string repoRoot)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var entry in LoadBaselineEntries(repoRoot))
        {
            map[entry.Path] = entry.Ceiling;
        }

        return map;
    }

    private static List<BaselineEntry> LoadBaselineEntries(string repoRoot)
    {
        var path = Path.Combine(
            repoRoot,
            "tests",
            "StepInDev.Quiz.Application.Tests",
            "Hygiene",
            "file-size-baseline.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var entries = new List<BaselineEntry>();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            entries.Add(new BaselineEntry(property.Name, property.Value.GetInt32()));
        }

        return entries;
    }

    private static Dictionary<string, int> LoadBiomeFileSizeOverrides(string repoRoot, List<string> problems)
    {
        var path = Path.Combine(repoRoot, "frontend", "stepindev-quiz-player", "biome.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var overrides = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!document.RootElement.TryGetProperty("overrides", out var overridesElement)
            || overridesElement.ValueKind != JsonValueKind.Array)
        {
            return overrides;
        }

        foreach (var item in overridesElement.EnumerateArray())
        {
            if (!TryGetMaxLines(item, out int maxLines))
            {
                continue;
            }

            var fileIncludes = GetFileIncludes(item);
            if (fileIncludes.Count == 0)
            {
                continue;
            }

            if (fileIncludes.Count != 1)
            {
                problems.Add(
                    "biome.json: give each grandfathered file its own noExcessiveLinesPerFile override instead of grouping "
                    + string.Join(", ", fileIncludes));
                continue;
            }

            var key = PlayerPrefix + fileIncludes[0];
            if (overrides.TryGetValue(key, out int existing))
            {
                problems.Add($"{key}: duplicate biome.json noExcessiveLinesPerFile override (maxLines {existing} and {maxLines})");
                continue;
            }

            overrides[key] = maxLines;
        }

        return overrides;
    }

    private static List<string> GetFileIncludes(JsonElement overrideElement)
    {
        var files = new List<string>();
        if (!overrideElement.TryGetProperty("includes", out var includes)
            || includes.ValueKind != JsonValueKind.Array)
        {
            return files;
        }

        foreach (var entry in includes.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var value = entry.GetString();
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            var candidate = value.StartsWith("**/", StringComparison.Ordinal) ? value[3..] : value;
            if (IsGlob(candidate))
            {
                continue;
            }

            files.Add(candidate);
        }

        return files;
    }

    private static bool IsGlob(string path) =>
        path.Contains('*', StringComparison.Ordinal)
        || path.Contains('?', StringComparison.Ordinal)
        || path.Contains('[', StringComparison.Ordinal);

    private static bool TryGetMaxLines(JsonElement overrideElement, out int maxLines)
    {
        maxLines = 0;
        if (!TryGetNestedProperty(
                overrideElement,
                ["linter", "rules", "style", "noExcessiveLinesPerFile", "options", "maxLines"],
                out var maxLinesElement))
        {
            return false;
        }

        return maxLinesElement.ValueKind == JsonValueKind.Number && maxLinesElement.TryGetInt32(out maxLines);
    }

    private static bool TryGetNestedProperty(
        JsonElement element,
        ReadOnlySpan<string> path,
        out JsonElement value)
    {
        value = element;
        foreach (var segment in path)
        {
            if (!value.TryGetProperty(segment, out value))
            {
                return false;
            }
        }

        return true;
    }

    private readonly record struct SourceFile(string RelativePath, int LineCount);

    private readonly record struct BaselineEntry(string Path, int Ceiling);
}
