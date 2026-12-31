using System.Diagnostics;
using System.Runtime.Versioning;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Hosting;
using StepInDev.Quiz.Desktop.Network;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class WebServerController
{
    private readonly MainViewModel _owner;
    private readonly DesktopWebServer? _server;
    private readonly DebounceGate _portSave = new();
    private bool _suppressPortSave;
    private bool _suppressStartWebServerOnLaunchSave;

    public WebServerController(MainViewModel owner, DesktopWebServer? server)
    {
        _owner = owner;
        _server = server;
    }

    public bool HasServer => _server is not null;

    private bool IsServerIdle => HasServer && !_owner.IsBusy && !_owner.IsInitializing;

    public bool CanStart() => IsServerIdle && !_owner.IsServerRunning && _owner.Port is not null;

    public bool CanStop() => IsServerIdle && _owner.IsServerRunning;

    public bool CanUseSelectedUrl() =>
        _owner.IsServerRunning && !string.IsNullOrWhiteSpace(_owner.SelectedUrl);

    public bool CanConfigureFirewall() =>
        _owner.IsWindowsFirewallAvailable && !_owner.IsConfiguringFirewall;

    public async Task StartAsync()
    {
        if (_server is null)
        {
            return;
        }

        var port = NormalizePort(_owner.Port);
        _owner.IsBusy = true;
        _owner.NotifyPortEnabledChanged();
        try
        {
            await PersistPortNowAsync(port);
            await _server.StartAsync(port);
            _owner.Port = port;
            RebuildUrls();
            _owner.IsServerRunning = true;
        }
        catch (OperationCanceledException)
        {
            _owner.IsServerRunning = false;
        }
        catch (Exception ex)
        {
            _owner.IsServerRunning = false;
            _owner.NotifyCaughtError(ex);
        }
        finally
        {
            _owner.IsBusy = false;
            _owner.NotifyPortEnabledChanged();
        }
    }

    public async Task StopAsync()
    {
        if (_server is null)
        {
            return;
        }

        _owner.IsBusy = true;
        _owner.NotifyPortEnabledChanged();
        try
        {
            await _server.StopAsync();
            _owner.IsServerRunning = false;
        }
        catch (Exception ex)
        {
            _owner.NotifyCaughtError(ex);
        }
        finally
        {
            _owner.IsBusy = false;
            _owner.NotifyPortEnabledChanged();
        }
    }

    public async Task ConfigureFirewallAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await ConfigureWindowsFirewallAsync();
    }

    [SupportedOSPlatform("windows")]
    private async Task ConfigureWindowsFirewallAsync()
    {
        _owner.IsConfiguringFirewall = true;
        try
        {
            var exePath = Environment.ProcessPath ?? string.Empty;
            var elevatedRunner = new WindowsElevatedProcessRunner();
            var result = await Task.Run(() => WindowsFirewall.Configure(exePath, elevatedRunner));

            var message = result switch
            {
                FirewallConfigResult.Success =>
                    "Теперь StepInDev Quiz сможет принимать подключения с других устройств в локальной сети, в том числе в сетях, которые Windows считает общедоступными.",
                FirewallConfigResult.Cancelled =>
                    "Чтобы изменить брандмауэр, нужны права администратора.",
                FirewallConfigResult.ExeNotFound =>
                    $"Исполняемый файл не найден:\n{exePath}",
                _ => "Не удалось обновить правила брандмауэра."
            };

            await ShellDialogs.ShowMessageAsync("Брандмауэр Windows", message);
        }
        finally
        {
            _owner.IsConfiguringFirewall = false;
        }
    }

    public Task CopyUrlAsync() => TakeCodeShareActions.CopyTextAsync(_owner.SelectedUrl);

    public async Task OpenUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(_owner.SelectedUrl))
        {
            return;
        }

        try
        {
            await ShellDialogs.OpenUriAsync(_owner.SelectedUrl);
        }
        catch (Exception ex)
        {
            _owner.NotifyCaughtError(ex);
        }
    }

    public void OnPortChanged(decimal? value)
    {
        if (value is null)
        {
            return;
        }

        RebuildUrls();
        if (_suppressPortSave || !_owner.Services.IsReady)
        {
            return;
        }

        _ = PersistPortDebouncedAsync(NormalizePort(value));
    }

    public void ToggleStartWebServerOnLaunch() =>
        _owner.StartWebServerOnLaunch = !_owner.StartWebServerOnLaunch;

    public void OnStartWebServerOnLaunchChanged(bool value)
    {
        if (_suppressStartWebServerOnLaunchSave || !_owner.Services.IsReady)
        {
            return;
        }

        _ = PersistStartWebServerOnLaunchAsync(value);
    }

    public async Task<UiPreferences> LoadUiPreferencesAsync()
    {
        var preferences = await _owner.Services.For<IUiPreferencesStore>().UseAsync(store => store.Load());
        var normalized = preferences.Normalized();
        _suppressPortSave = true;
        _suppressStartWebServerOnLaunchSave = true;
        try
        {
            _owner.Port = normalized.Port;
            _owner.StartWebServerOnLaunch = normalized.StartWebServerOnLaunch;
        }
        finally
        {
            _suppressPortSave = false;
            _suppressStartWebServerOnLaunchSave = false;
        }

        RebuildUrls();
        return normalized;
    }

    public void RebuildUrls()
    {
        if (!HasServer)
        {
            return;
        }

        var port = NormalizePort(_owner.Port);
        var previous = _owner.SelectedUrl;
        var urls = HostListenUrls.Build(
            AvailableIps.GetIps(),
            MdnsHostName.TryGetLocalUrlHost(out var mdns) ? mdns : null,
            port);

        _owner.Urls.Clear();
        foreach (var url in urls)
        {
            _owner.Urls.Add(url);
        }

        if (previous is not null && urls.Contains(previous, StringComparer.Ordinal))
        {
            _owner.SelectedUrl = previous;
        }
        else
        {
            _owner.SelectedUrl = urls.Count > 0 ? urls[0] : null;
        }
    }

    public static int NormalizePort(decimal? port)
    {
        if (port is null)
        {
            return UiPreferences.DefaultPort;
        }

        var value = (int)port.Value;
        return new UiPreferences(UiPreferences.DefaultTreePaneWidth, value).Normalized().Port;
    }

    private async Task PersistStartWebServerOnLaunchAsync(bool startWebServerOnLaunch)
    {
        try
        {
            await _owner.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => current with { StartWebServerOnLaunch = startWebServerOnLaunch }));
        }
        catch (Exception ex)
        {
            _owner.NotifyCaughtError(ex);
        }
    }

    private async Task PersistPortDebouncedAsync(int port)
    {
        try
        {
            await _portSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await PersistPortCoreAsync(port, cancellationToken);
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _owner.NotifyCaughtError(ex);
        }
    }

    private async Task PersistPortNowAsync(int port)
    {
        try
        {
            await _portSave.RunAsync(cancellationToken => PersistPortCoreAsync(port, cancellationToken));
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _owner.NotifyCaughtError(ex);
        }
    }

    private Task<UiPreferences> PersistPortCoreAsync(int port, CancellationToken cancellationToken) =>
        _owner.Services.For<IUiPreferencesStore>().UseAsync(store =>
            store.Update(current => current with { Port = port }, cancellationToken));
}
