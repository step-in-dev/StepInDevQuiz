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
    public async Task Load_DefaultScale_SetsPerRowFromBounds()
    {
        await using var host = CreateHost(MarkScalePreferences.Empty);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Bands, Has.Count.EqualTo(9));
        Assert.That(vm.Bands[0].MinFromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[0].MaxFromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[^3].MaxFromPercent, Is.EqualTo(98));
        Assert.That(vm.Bands[^2].MaxFromPercent, Is.EqualTo(99));
        Assert.That(vm.Bands[^1].MaxFromPercent, Is.EqualTo(100));
    }

    [Test]
    public async Task AddBand_TightensEarlierRowMaxBounds()
    {
        await using var host = CreateHost(MarkScalePreferences.Empty);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Bands[^2].MaxFromPercent, Is.EqualTo(99));

        vm.AddBandCommand.Execute(null);

        Assert.That(vm.Bands, Has.Count.EqualTo(10));
        Assert.That(vm.Bands[^3].MaxFromPercent, Is.EqualTo(98));
        Assert.That(vm.Bands[^2].MaxFromPercent, Is.EqualTo(99));
        Assert.That(vm.Bands[^1].MaxFromPercent, Is.EqualTo(100));
    }

    [Test]
    public async Task AddBand_AfterFullScale_AppendsFeasibleThreshold()
    {
        await using var host = CreateHost(MarkScalePreferences.Empty);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Bands, Has.Count.EqualTo(9));

        vm.AddBandCommand.Execute(null);

        Assert.That(vm.Bands, Has.Count.EqualTo(10));
        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[^1].Label, Is.Empty);
        Assert.That(vm.Bands[^1].FromPercent, Is.Not.Null);
        Assert.That(
            vm.Bands.Select(b => (int)b.FromPercent!).Distinct().Count(),
            Is.EqualTo(10));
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
    public async Task FromEdit_CascadesNeighborBackward()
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

        vm.Bands[2].FromPercent = 15;

        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[1].FromPercent, Is.EqualTo(14));
        Assert.That(vm.Bands[2].FromPercent, Is.EqualTo(15));
        Assert.That(vm.Bands[3].FromPercent, Is.EqualTo(50));
        Assert.That(vm.Bands[1].ToPercent, Is.EqualTo(14));
        Assert.That(vm.Bands[2].ToPercent, Is.EqualTo(49));
    }

    [Test]
    public async Task FromEdit_ClearedValue_KeepsCommittedThresholds()
    {
        var scale = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "1"),
                new MarkScaleBand(40, "2")
            ]);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        vm.Bands[1].FromPercent = null;

        Assert.That(vm.Bands[1].FromPercent, Is.Null);
        Assert.That(vm.Bands[1].ToPercent, Is.EqualTo(100));
        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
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
    public async Task RemoveBand_FirstRow_ForcesNewFirstToZero()
    {
        var scale = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "0"),
                new MarkScaleBand(1, "3"),
                new MarkScaleBand(31, "4")
            ]);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        vm.RemoveBandCommand.Execute(vm.Bands[0]);

        Assert.That(vm.Bands, Has.Count.EqualTo(2));
        Assert.That(vm.Bands[0].FromPercent, Is.EqualTo(0));
        Assert.That(vm.Bands[0].IsFromEditable, Is.False);
        Assert.That(vm.Bands[0].Label, Is.EqualTo("3"));
        Assert.That(vm.Bands[1].FromPercent, Is.EqualTo(31));
        Assert.That(vm.Bands[0].ToPercent, Is.EqualTo(30));
        Assert.That(vm.Bands[1].ToPercent, Is.EqualTo(100));
    }

    [Test]
    public async Task RemoveBand_AtMinBandCount_IsDisabled()
    {
        var scale = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "2"),
                new MarkScaleBand(50, "5")
            ]);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.RemoveBandCommand.CanExecute(vm.Bands[1]), Is.False);

        vm.RemoveBandCommand.Execute(vm.Bands[1]);

        Assert.That(vm.Bands, Has.Count.EqualTo(MarkScalePreferences.MinBandCount));
        Assert.That(vm.Bands[0].Label, Is.EqualTo("2"));
        Assert.That(vm.Bands[1].Label, Is.EqualTo("5"));
    }

    [Test]
    public async Task RemoveBand_AboveMinBandCount_RemovesDownToFloor()
    {
        var scale = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "2"),
                new MarkScaleBand(40, "4"),
                new MarkScaleBand(70, "5")
            ]);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.RemoveBandCommand.CanExecute(vm.Bands[2]), Is.True);

        vm.RemoveBandCommand.Execute(vm.Bands[2]);

        Assert.That(vm.Bands, Has.Count.EqualTo(2));
        Assert.That(vm.Bands[0].Label, Is.EqualTo("2"));
        Assert.That(vm.Bands[1].Label, Is.EqualTo("4"));
        Assert.That(vm.Bands[1].ToPercent, Is.EqualTo(100));
        Assert.That(vm.RemoveBandCommand.CanExecute(vm.Bands[1]), Is.False);

        vm.RemoveBandCommand.Execute(vm.Bands[1]);

        Assert.That(vm.Bands, Has.Count.EqualTo(MarkScalePreferences.MinBandCount));
    }

    [Test]
    public async Task AddBand_AtMaxBandCount_IsNoOp()
    {
        var bands = Enumerable.Range(0, MarkScalePreferences.MaxBandCount)
            .Select(i => new MarkScaleBand(i, i.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        var scale = new MarkScalePreferences(Enabled: true, bands);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Bands, Has.Count.EqualTo(MarkScalePreferences.MaxBandCount));

        vm.AddBandCommand.Execute(null);

        Assert.That(vm.Bands, Has.Count.EqualTo(MarkScalePreferences.MaxBandCount));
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
        Assert.That(vm.Status, Does.Contain("Укажите отметку"));
        Assert.That(host.Store.Load().Result.Bands, Has.Count.EqualTo(9));
    }

    [Test]
    public async Task Enabling_WithFewerThanMinBands_SeedsFactoryScale()
    {
        var scale = new MarkScalePreferences(Enabled: false, []);
        await using var host = CreateHost(scale);
        var vm = new MarkScaleSettingsViewModel(host.Shell);
        await vm.LoadAsync();

        Assert.That(vm.Enabled, Is.False);
        Assert.That(vm.Bands, Is.Empty);

        vm.Enabled = true;

        Assert.That(vm.Enabled, Is.True);
        Assert.That(vm.Bands, Has.Count.EqualTo(MarkScalePreferences.Empty.Bands.Count));
        Assert.That(vm.Bands[0].Label, Is.EqualTo(MarkScalePreferences.Empty.Bands[0].Label));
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
