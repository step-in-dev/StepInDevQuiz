using System.Text;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class BuiltInMaterialCatalogTests
{
    private static readonly string[] ExpectedPackIds = ["stepindev", "programs-rb"];

    [Test]
    public void Packs_ContainsBothBundledPacks()
    {
        Assert.That(BuiltInMaterialCatalog.Packs.Select(pack => pack.Id), Is.EqualTo(ExpectedPackIds));
        Assert.That(BuiltInMaterialCatalog.TryGetPack("stepindev", out var stepInDev), Is.True);
        Assert.That(stepInDev!.DisplayName, Is.EqualTo("StepInDev"));
        Assert.That(stepInDev.VirtualFolderName, Is.EqualTo("StepInDev"));
        Assert.That(BuiltInMaterialCatalog.TryGetPack("programs-rb", out var programs), Is.True);
        Assert.That(programs!.DisplayName, Is.EqualTo("Программы по инф-ке РБ 2026/2027"));
        Assert.That(programs.VirtualFolderName, Does.Not.Contain("/"));
        Assert.That(BuiltInMaterialCatalog.TryGetPack("missing", out var missing), Is.False);
        Assert.That(missing, Is.Null);
    }

    [Test]
    public void DefaultSelections_IsStepInDevOnly()
    {
        Assert.That(
            BuiltInMaterialCatalog.DefaultSelections,
            Is.EqualTo(new[] { MaterialSelection.BuiltIn("stepindev") }));
    }

    [Test]
    public void StepInDevPack_ListsSixNonEmptyRussianFiles()
    {
        Assert.That(BuiltInMaterialCatalog.TryGetPack("stepindev", out var pack), Is.True);
        var files = BuiltInMaterialCatalog.ListFiles(pack!);

        Assert.That(files, Has.Count.EqualTo(6));
        Assert.That(files, Does.Contain("Основы Python.txt"));
        foreach (var fileName in files)
        {
            using var stream = BuiltInMaterialCatalog.OpenFile(pack!, fileName);
            Assert.That(stream, Is.Not.Null, fileName);
            using var reader = new StreamReader(stream!, Encoding.UTF8);
            var text = reader.ReadToEnd();
            Assert.That(text.Length, Is.GreaterThan(100), fileName);
            Assert.That(text.Any(ch => ch >= 'А' && ch <= 'я'), Is.True, fileName);
        }
    }

    [Test]
    public void ProgramsRbPack_ListsThreeNonEmptyFiles()
    {
        Assert.That(BuiltInMaterialCatalog.TryGetPack("programs-rb", out var pack), Is.True);
        var files = BuiltInMaterialCatalog.ListFiles(pack!);

        Assert.That(files, Has.Count.EqualTo(3));
        Assert.That(files, Does.Contain("6-9 классы.txt"));
        Assert.That(BuiltInMaterialCatalog.CountFiles(pack!), Is.EqualTo(3));
    }
}
