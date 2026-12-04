using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class MarkScaleSettingsViewModelTests
{
    [Test]
    public void Editor_DefaultScale_SetsPerRowFromBounds()
    {
        var editor = new MarkScaleEditorViewModel(FakeMarkScaleService.Starter());

        Assert.That(editor.Bands, Has.Count.EqualTo(9));
        Assert.That(editor.Bands[0].MinFromPercent, Is.EqualTo(0));
        Assert.That(editor.Bands[0].MaxFromPercent, Is.EqualTo(0));
        Assert.That(editor.Bands[^3].MaxFromPercent, Is.EqualTo(98));
        Assert.That(editor.Bands[^2].MaxFromPercent, Is.EqualTo(99));
        Assert.That(editor.Bands[^1].MaxFromPercent, Is.EqualTo(100));
    }

    [Test]
    public void Editor_AddBand_TightensEarlierRowMaxBounds()
    {
        var editor = new MarkScaleEditorViewModel(FakeMarkScaleService.Starter());

        Assert.That(editor.Bands[^2].MaxFromPercent, Is.EqualTo(99));

        editor.AddBandCommand.Execute(null);

        Assert.That(editor.Bands, Has.Count.EqualTo(10));
        Assert.That(editor.Bands[^3].MaxFromPercent, Is.EqualTo(98));
        Assert.That(editor.Bands[^2].MaxFromPercent, Is.EqualTo(99));
        Assert.That(editor.Bands[^1].MaxFromPercent, Is.EqualTo(100));
    }

    [Test]
    public void Editor_FromEdit_CascadesNeighborForward()
    {
        var editor = CreateEditor(
            new MarkScaleBand(0, "1"),
            new MarkScaleBand(20, "2"),
            new MarkScaleBand(30, "3"),
            new MarkScaleBand(50, "4"));

        editor.Bands[2].FromPercent = 55;

        Assert.That(editor.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(editor.Bands[1].FromPercent, Is.EqualTo(20));
        Assert.That(editor.Bands[2].FromPercent, Is.EqualTo(55));
        Assert.That(editor.Bands[3].FromPercent, Is.EqualTo(56));
    }

    [Test]
    public void Editor_FromEdit_CascadesNeighborBackward()
    {
        var editor = CreateEditor(
            new MarkScaleBand(0, "1"),
            new MarkScaleBand(20, "2"),
            new MarkScaleBand(30, "3"),
            new MarkScaleBand(50, "4"));

        editor.Bands[2].FromPercent = 15;

        Assert.That(editor.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(editor.Bands[1].FromPercent, Is.EqualTo(14));
        Assert.That(editor.Bands[2].FromPercent, Is.EqualTo(15));
        Assert.That(editor.Bands[3].FromPercent, Is.EqualTo(50));
    }

    [Test]
    public async Task Dialog_Load_SelectsFirstScale()
    {
        await using var host = CreateHost(FakeMarkScaleService.Starter(), OtherScale());
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Scales, Has.Count.EqualTo(2));
        Assert.That(vm.SelectedScale, Is.Not.Null);
        Assert.That(vm.HasNoScales, Is.False);
    }

    [Test]
    public async Task Dialog_AddScale_StartsWithStarterBands()
    {
        await using var host = CreateHost();
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.HasNoScales, Is.True);

        vm.AddScaleCommand.Execute(null);

        Assert.That(vm.Scales, Has.Count.EqualTo(1));
        Assert.That(vm.SelectedScale!.Name, Is.EqualTo("Новая шкала"));
        Assert.That(vm.SelectedScale.Bands, Has.Count.EqualTo(MarkScale.StarterBands.Count));
        Assert.That(vm.HasNoScales, Is.False);
    }

    [Test]
    public async Task Dialog_RemoveUnusedScale_DoesNotAsk()
    {
        await using var host = CreateHost(FakeMarkScaleService.Starter());
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        var asked = false;
        vm.ConfirmAsync = (_, _) =>
        {
            asked = true;
            return Task.FromResult(true);
        };
        await vm.LoadAsync();

        await vm.RemoveSelectedScaleCommand.ExecuteAsync(null);

        Assert.That(asked, Is.False);
        Assert.That(vm.HasNoScales, Is.True);
    }

    [Test]
    public async Task Dialog_RemoveUsedScale_AsksConfirmation()
    {
        var starter = FakeMarkScaleService.Starter();
        await using var host = CreateHost(starter);
        host.MarkScales.SetUsage(starter.Id, 3);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        string? message = null;
        vm.ConfirmAsync = (_, text) =>
        {
            message = text;
            return Task.FromResult(false);
        };
        await vm.LoadAsync();

        await vm.RemoveSelectedScaleCommand.ExecuteAsync(null);

        Assert.That(message, Does.Contain("3"));
        Assert.That(message, Does.Contain("Без шкалы"));
        Assert.That(vm.Scales, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Dialog_Save_PersistsLibrary()
    {
        await using var host = CreateHost(FakeMarkScaleService.Starter());
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        var closed = false;
        vm.CloseRequested = () => closed = true;
        await vm.LoadAsync();
        vm.SelectedScale!.Name = "Обновлённая";

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.That(closed, Is.True);
        Assert.That(host.MarkScales.SaveLibraryCallCount, Is.EqualTo(1));
        Assert.That(host.MarkScales.Scales[0].Name, Is.EqualTo("Обновлённая"));
        Assert.That(host.Shell.MarkScales[0].Name, Is.EqualTo("Обновлённая"));
    }

    private static MarkScaleEditorViewModel CreateEditor(params MarkScaleBand[] bands) =>
        new(new MarkScaleContent(Guid.NewGuid(), "Тест", bands));

    private static MarkScaleContent OtherScale() =>
        new(
            Guid.Parse("b2222222-2222-4222-8222-222222222222"),
            "Пятибалльная",
            [
                new MarkScaleBand(0, "2"),
                new MarkScaleBand(40, "3"),
                new MarkScaleBand(60, "4"),
                new MarkScaleBand(80, "5")
            ]);

    private static Host CreateHost(params MarkScaleContent[] scales) => new(scales);

    private sealed class Host : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        public Host(params MarkScaleContent[] scales)
        {
            MarkScales = new FakeMarkScaleService(scales);
            var services = new ServiceCollection();
            services.AddSingleton<IMarkScaleService>(MarkScales);
            _provider = services.BuildServiceProvider();
            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            Shell.MarkScales = scales;
        }

        public FakeMarkScaleService MarkScales { get; }

        public MainViewModel Shell { get; }

        public ValueTask DisposeAsync()
        {
            _provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
