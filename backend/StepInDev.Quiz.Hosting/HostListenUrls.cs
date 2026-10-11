using System.Net;
using System.Net.Sockets;

namespace StepInDev.Quiz.Hosting;

public static class HostListenUrls
{
    public static IReadOnlyList<string> Build(
        IEnumerable<IPAddress> addresses,
        string? mdnsHost,
        int port)
    {
        ArgumentNullException.ThrowIfNull(addresses);

        var hosts = new List<string>();
        foreach (var address in addresses)
        {
            hosts.Add(address.AddressFamily == AddressFamily.InterNetwork
                ? address.ToString()
                : $"[{address}]");
        }

        if (!string.IsNullOrWhiteSpace(mdnsHost))
        {
            hosts.Add(mdnsHost);
        }

        if (hosts.Count == 0)
        {
            hosts.Add(IPAddress.Loopback.ToString());
        }

#pragma warning disable S5332 // Desktop LAN hosting for students on the local network.
        return hosts
            .AsEnumerable()
            .Reverse()
            .Select(host => $"http://{host}:{port}/")
            .ToArray();
#pragma warning restore S5332
    }
}
