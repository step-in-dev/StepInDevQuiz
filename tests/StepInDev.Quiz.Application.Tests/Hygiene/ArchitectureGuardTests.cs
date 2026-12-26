using System.Xml.Linq;

namespace StepInDev.Quiz.Application.Tests.Hygiene;

[TestFixture]
public sealed class ArchitectureGuardTests
{
    private const string DomainProject = "backend/StepInDev.Quiz.Domain/StepInDev.Quiz.Domain.csproj";
    private const string ApplicationProject = "backend/StepInDev.Quiz.Application/StepInDev.Quiz.Application.csproj";

    private static readonly Dictionary<string, string[]> ExpectedProjectReferences = new(StringComparer.Ordinal)
    {
        [DomainProject] = [],
        [ApplicationProject] = ["StepInDev.Quiz.Domain"],
        ["backend/StepInDev.Quiz.Infrastructure/StepInDev.Quiz.Infrastructure.csproj"] =
        [
            "StepInDev.Quiz.Domain",
            "StepInDev.Quiz.Application",
        ],
        ["backend/StepInDev.Quiz.Hosting/StepInDev.Quiz.Hosting.csproj"] =
        [
            "StepInDev.Quiz.Application",
            "StepInDev.Quiz.Infrastructure",
        ],
        ["desktop/StepInDev.Quiz.Desktop/StepInDev.Quiz.Desktop.csproj"] =
        [
            "StepInDev.Quiz.Application",
            "StepInDev.Quiz.Hosting",
        ],
    };

    private static readonly string[] ForbiddenApplicationPackagePrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.Data.Sqlite",
        "Microsoft.AspNetCore",
        "Avalonia",
        "OpenAI",
    ];

    private static readonly string[] ForbiddenViewModelReferences =
    [
        "StepInDev.Quiz.Infrastructure",
        "Microsoft.EntityFrameworkCore",
    ];

    private static readonly HashSet<string> SkipDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin",
        "obj",
    };

    [Test]
    public void Production_projects_match_expected_layer_references()
    {
        var repoRoot = HygieneRepoPaths.FindRepoRoot();
        var discovered = DiscoverProductionProjects(repoRoot);
        var expected = ExpectedProjectReferences.Keys.OrderBy(static path => path, StringComparer.Ordinal).ToArray();
        Assert.That(
            discovered,
            Is.EqualTo(expected),
            "Update ExpectedProjectReferences deliberately when adding or removing a production project.");

        var problems = new List<string>();
        foreach (var projectPath in expected)
        {
            var document = LoadProject(repoRoot, projectPath);
            var actualRefs = ReadProjectReferences(document)
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToArray();
            var expectedRefs = ExpectedProjectReferences[projectPath]
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToArray();
            if (!actualRefs.SequenceEqual(expectedRefs, StringComparer.Ordinal))
            {
                problems.Add(
                    $"{projectPath}: expected [{string.Join(", ", expectedRefs)}], found [{string.Join(", ", actualRefs)}]");
            }
        }

        Assert.That(problems, Is.Empty, () => string.Join(Environment.NewLine, problems));
    }

    [Test]
    public void Domain_has_no_external_package_or_framework_dependencies()
    {
        var repoRoot = HygieneRepoPaths.FindRepoRoot();
        var document = LoadProject(repoRoot, DomainProject);
        var packages = ReadIncludeValues(document, "PackageReference");
        var frameworks = ReadIncludeValues(document, "FrameworkReference");

        Assert.Multiple(() =>
        {
            Assert.That(packages, Is.Empty, () => $"{DomainProject} must not reference NuGet packages.");
            Assert.That(frameworks, Is.Empty, () => $"{DomainProject} must not reference framework packs.");
        });
    }

    [Test]
    public void Application_does_not_reference_infrastructure_web_or_ui_packages()
    {
        var repoRoot = HygieneRepoPaths.FindRepoRoot();
        var document = LoadProject(repoRoot, ApplicationProject);
        var frameworks = ReadIncludeValues(document, "FrameworkReference");
        var forbiddenPackages = ReadIncludeValues(document, "PackageReference")
            .Where(IsForbiddenApplicationPackage)
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(frameworks, Is.Empty, () => $"{ApplicationProject} must not reference framework packs.");
            Assert.That(
                forbiddenPackages,
                Is.Empty,
                () => $"{ApplicationProject} must not reference infrastructure, web, UI, or LLM SDK packages.");
        });
    }

    [Test]
    public void Desktop_viewmodels_do_not_reference_infrastructure_or_ef_core()
    {
        var repoRoot = HygieneRepoPaths.FindRepoRoot();
        var viewModelsRoot = Path.Combine(repoRoot, "desktop", "StepInDev.Quiz.Desktop", "ViewModels");
        Assert.That(Directory.Exists(viewModelsRoot), Is.True, "Desktop ViewModels directory not found.");

        var violations = new List<string>();
        foreach (var file in EnumerateCSharpFiles(viewModelsRoot))
        {
            var content = File.ReadAllText(file);
            var relativePath = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
            foreach (var forbidden in ForbiddenViewModelReferences)
            {
                if (content.Contains(forbidden, StringComparison.Ordinal))
                {
                    violations.Add($"{relativePath}: references {forbidden}");
                }
            }
        }

        Assert.That(violations, Is.Empty, () => string.Join(Environment.NewLine, violations));
    }

    private static string[] DiscoverProductionProjects(string repoRoot)
    {
        var projects = new List<string>();
        foreach (var folder in new[] { "backend", "desktop" })
        {
            var root = Path.Combine(repoRoot, folder);
            if (!Directory.Exists(root))
            {
                continue;
            }

            CollectFiles(root, ".csproj", repoRoot, projects);
        }

        return projects.OrderBy(static path => path, StringComparer.Ordinal).ToArray();
    }

    private static List<string> EnumerateCSharpFiles(string root)
    {
        var files = new List<string>();
        CollectFiles(root, ".cs", rootPrefix: null, files);
        return files;
    }

    private static void CollectFiles(string root, string extension, string? rootPrefix, List<string> results)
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
                if (!string.Equals(Path.GetExtension(fullPath), extension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                results.Add(rootPrefix is null
                    ? fullPath
                    : Path.GetRelativePath(rootPrefix, fullPath).Replace('\\', '/'));
            }
        }
    }

    private static XDocument LoadProject(string repoRoot, string relativePath)
    {
        var fullPath = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return XDocument.Load(fullPath);
    }

    private static string[] ReadProjectReferences(XDocument document) =>
        ReadIncludeValues(document, "ProjectReference")
            .Select(static include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))
            .ToArray();

    private static string[] ReadIncludeValues(XDocument document, string elementName) =>
        document
            .Descendants()
            .Where(element => element.Name.LocalName == elementName)
            .Select(static element => element.Attribute("Include")?.Value)
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Select(static value => value!)
            .ToArray();

    private static bool IsForbiddenApplicationPackage(string packageName) =>
        ForbiddenApplicationPackagePrefixes.Any(prefix =>
            packageName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
