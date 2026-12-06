using System.Net;
using System.Net.Sockets;

namespace GeDeals.Collectors.Http;

/// <summary>The name of a site points to this PC, to the network at home, or to no real place.</summary>
internal sealed class UnsafeAddressException(string host) : IOException($"{host} does not point to a public address.");

/// <summary>
/// Connects only to public addresses, for all sites (docs/PLAN_MARKET.md, section 3.5). Asked again for each connection, because a name can be moved later,
/// and the address that was checked is the one that is used.
/// </summary>
internal sealed class SafeAddresses(Func<string, CancellationToken, Task<IPAddress[]>>? find = null)
{
    private static readonly IPNetwork[] NotPublic =
    [
        .. new[]
        {
            "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24", "192.88.99.0/24", "192.168.0.0/16",
            "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/4", "240.0.0.0/4",
            "2001::/23", "2001:db8::/32", "2002::/16", "3fff::/20", // these have another address inside, or are for examples
        }.Select(n => IPNetwork.Parse(n)),
    ];

    private static readonly IPNetwork PublicV6 = IPNetwork.Parse("2000::/3");

    public static bool IsPublic(IPAddress address)
    {
        var real = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return (real.AddressFamily == AddressFamily.InterNetwork || PublicV6.Contains(real)) && !Array.Exists(NotPublic, n => n.Contains(real));
    }

    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var (host, port) = (context.DnsEndPoint.Host, context.DnsEndPoint.Port);
        var addresses = await (find ?? Dns.GetHostAddressesAsync)(host, ct);
        if (addresses.Length == 0 || !Array.TrueForAll(addresses, IsPublic))
            throw new UnsafeAddressException(host);
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
