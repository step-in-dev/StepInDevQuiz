using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Converters;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class MarkScaleSettingsViewModelTests
{
    [Test]
    public async Task AddBand_AfterFullScale_AppendsFeasibleThreshold()
    {
        await using var host = CreateHost(MarkScalePreferences.Empty);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Bands, Has.Count.EqualTo(11));

        vm.AddBandCommand.Execute(null);

        Assert.That(vm.Bands, Has.Count.EqualTo(12));
        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[^1].Label, Is.Empty);
        Assert.That(vm.Bands[^1].FromPercent, Is.Not.Null);
        Assert.That(
            vm.Bands.Select(b => (int)b.FromPercent!).Distinct().Count(),
            Is.EqualTo(12));
        Assert.That(vm.Bands[^1].ToPercent, Is.EqualTo(100));
    }

    [Test]
    public async Task AddBand_WhenRoomAtEnd_UsesNextFrom()
    {
        var scale = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "1"),
                new MarkScaleBand(50, "2")
            ]);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        vm.AddBandCommand.Execute(null);

        Assert.That(vm.Bands[^1].FromPercent, Is.EqualTo(51));
        Assert.That(vm.Bands[^1].ToPercent, Is.EqualTo(100));
        Assert.That(vm.Bands[1].ToPercent, Is.EqualTo(50));
    }

    [Test]
    public async Task FromEdit_CascadesNeighborForward()
    {
        var scale = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "1"),
                new MarkScaleBand(20, "2"),
                new MarkScaleBand(30, "3"),
                new MarkScaleBand(50, "4")
            ]);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        vm.Bands[2].FromPercent = 55;

        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[1].FromPercent, Is.EqualTo(20));
        Assert.That(vm.Bands[2].FromPercent, Is.EqualTo(55));
        Assert.That(vm.Bands[3].FromPercent, Is.EqualTo(56));
        Assert.That(vm.Bands[2].ToPercent, Is.EqualTo(55));
        Assert.That(vm.Bands[3].ToPercent, Is.EqualTo(100));
    }

    [Test]
    public async Task FromEdit_FirstBandStaysZero()
    {
        await using var host = CreateHost(MarkScalePreferences.Empty);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Bands[0].IsFromEditable, Is.False);

        vm.Bands[0].FromPercent = 40;

        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
    }

    [Test]
    public async Task Save_EmptyLabel_ShowsStatusAndDoesNotClose()
    {
        await using var host = CreateHost(MarkScalePreferences.Empty);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();
        var closed = false;
        vm.CloseRequested = () => closed = true;

        vm.AddBandCommand.Execute(null);
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.That(closed, Is.False);
        Assert.That(vm.Status, Does.Contain("Укажите оценку"));
        Assert.That(host.Store.Load().Result.Bands, Has.Count.EqualTo(11));
    }

    [Test]
    public void BoolToGridLength_WhenHidden_IsZero()
    {
        var length = (GridLength)BoolToGridLengthConverter.Instance.Convert(
            false,
            typeof(GridLength),
            "55",
            System.Globalization.CultureInfo.InvariantCulture)!;

        Assert.That(length.IsAbsolute, Is.True);
        Assert.That(length.Value, Is.EqualTo(0));
    }

    [Test]
    public void BoolToGridLength_WhenShown_UsesParameterPixels()
    {
        var length = (GridLength)BoolToGridLengthConverter.Instance.Convert(
            true,
            typeof(GridLength),
            "55",
            System.Globalization.CultureInfo.InvariantCulture)!;

        Assert.That(length.Value, Is.EqualTo(55));
    }

    private static Host CreateHost(MarkScalePreferences preferences) => new(preferences);

    private sealed class Host : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        public Host(MarkScalePreferences preferences)
        {
            Store = new FakeMarkScalePreferencesStore(preferences);
            _provider = new ServiceCollection()
                .AddSingleton<IMarkScalePreferencesStore>(Store)
                .BuildServiceProvider();
            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            Shell.ApplyMarkScalePreferences(preferences);
        }

        public FakeMarkScalePreferencesStore Store { get; }

        public MainViewModel Shell { get; }

        public ValueTask DisposeAsync()
        {
            _provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
