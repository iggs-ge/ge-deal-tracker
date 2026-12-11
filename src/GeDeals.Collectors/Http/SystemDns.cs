using System.Net;
using GeDeals.Core.Contracts;

namespace GeDeals.Collectors.Http;

/// <summary>
/// The DNS check of the list of US shops (docs/PLAN_0.14.md, section 6.1, way B) through the resolver of this PC: at most 20 lookups a second, one at a
/// time. No request goes to any shop.
/// </summary>
internal sealed class SystemDns(TimeProvider clock) : IDnsLookup
{
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(50);
    private readonly SemaphoreSlim _one = new(1, 1);

    public async Task<IPAddress[]> AddressesAsync(string host, CancellationToken ct)
    {
        await _one.WaitAsync(ct);
        try
        {
            return await Dns.GetHostAddressesAsync(host, ct);
        }
        finally
        {
            await Task.Delay(Gap, clock, CancellationToken.None);
            _one.Release();
        }
    }
}
