using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http;

namespace StepInDev.Quiz.Hosting;

public static class ClientIp
{
    public static string? From(HttpContext? httpContext)
    {
        var address = httpContext?.Connection.RemoteIpAddress;
        if (address is null)
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        else if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
        {
            // Drop interface scope (%eth0 / ScopeId) so link-local peers compare equal
            // and ToString() stays within ClientIpAddressMaxLength.
            address = new IPAddress(address.GetAddressBytes());
        }

        return address.ToString();
    }
}
