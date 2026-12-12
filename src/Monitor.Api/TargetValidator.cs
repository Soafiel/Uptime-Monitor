using System.Net;
using System.Net.Sockets;
using Monitor.Contracts;

namespace Monitor.Api;

public static class TargetValidator
{
    public static async Task<bool> ResolvesToPrivateAddressAsync(string host, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(3));

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, cts.Token);
            return addresses.Any(a => !AddressPolicy.IsPublic(a));
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }
}
