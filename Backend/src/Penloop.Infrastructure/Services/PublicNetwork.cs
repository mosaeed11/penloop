using System.Net;
using System.Net.Sockets;

namespace Penloop.Infrastructure.Services;

/// <summary>
/// Keeps the scanner on the public internet. A client could point a verified domain at 127.0.0.1 or at a
/// cloud metadata address and use us to read our own network, so the address is checked when connecting.
/// </summary>
public static class PublicNetwork
{
    private static readonly IPNetwork[] Blocked = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12",
        "192.0.0.0/24", "192.0.2.0/24", "192.88.99.0/24", "192.168.0.0/16", "198.18.0.0/15",
        "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/4", "240.0.0.0/4",
        "2001::/32", "2001:db8::/32", "2002::/16"
    }.Select(IPNetwork.Parse).ToArray();

    private static readonly IPNetwork PublicV6 = IPNetwork.Parse("2000::/3");

    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6 && !PublicV6.Contains(address))
        {
            return false;
        }
        return !Blocked.Any(network => network.Contains(address));
    }

    /// <summary>Connects to the exact address that was checked, so DNS can't answer differently a moment later.</summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        var allowed = addresses.Where(IsPublic).ToArray();
        if (allowed.Length == 0)
        {
            throw new HttpRequestException($"{context.DnsEndPoint.Host} does not have a public address.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
