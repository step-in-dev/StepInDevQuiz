using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace StepInDev.Quiz.Desktop.Network;

public static class AvailableIps
{
    public static IPAddress[] GetIps()
    {
        var result = new List<IPAddress>();

        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            if (networkInterface.NetworkInterfaceType is NetworkInterfaceType.Loopback
                or NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            foreach (var address in networkInterface.GetIPProperties().UnicastAddresses.Select(ip => ip.Address))
            {
                if (address.AddressFamily == AddressFamily.InterNetwork
                    || address is { AddressFamily: AddressFamily.InterNetworkV6, IsIPv6LinkLocal: false })
                {
                    result.Add(address);
                }
            }
        }

        return [.. result];
    }
}
