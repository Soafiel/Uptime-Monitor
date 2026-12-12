using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Monitor.Contracts;

namespace Monitor.Checker;

public sealed class HttpChecker(bool allowPrivateTargets = false)
{
    public async Task<CheckCompleted> CheckAsync(MonitorDefinition def, int attempt, CancellationToken ct)
    {
        double? dnsMs = null, connectMs = null, ttfbMs = null;
        DateTimeOffset? sslExpires = null;
        var started = DateTimeOffset.UtcNow;
        var total = Stopwatch.StartNew();

        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            PooledConnectionLifetime = TimeSpan.Zero,
            ConnectCallback = async (ctx, token) =>
            {
                var sw = Stopwatch.StartNew();
                var addresses = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, token);
                dnsMs = sw.Elapsed.TotalMilliseconds;

                if (!allowPrivateTargets)
                {
                    addresses = addresses.Where(AddressPolicy.IsPublic).ToArray();
                    if (addresses.Length == 0)
                        throw new InvalidOperationException("Target resolves to a private or reserved address (blocked)");
                }

                sw.Restart();
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses, ctx.DnsEndPoint.Port, token);
                    connectMs = sw.Elapsed.TotalMilliseconds;
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                {
                    if (cert is not null)
                    {
                        var c2 = cert as X509Certificate2 ?? new X509Certificate2(cert);
                        sslExpires = new DateTimeOffset(c2.NotAfter.ToUniversalTime(), TimeSpan.Zero);
                    }
                    return errors == SslPolicyErrors.None;
                }
            }
        };

        using var http = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MiniUptime/0.1");

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(def.TimeoutSeconds));

        try
        {
            using var resp = await http.GetAsync(def.Url, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            ttfbMs = total.Elapsed.TotalMilliseconds;

            await using var body = await resp.Content.ReadAsStreamAsync(timeoutCts.Token);
            await body.CopyToAsync(Stream.Null, timeoutCts.Token);
            var totalMs = total.Elapsed.TotalMilliseconds;

            var status = (int)resp.StatusCode;
            var ok = status == def.ExpectedStatus;
            return new CheckCompleted(def.Name, def.Url, started, ok, status,
                ok ? null : $"Unexpected status {status}, expected {def.ExpectedStatus}",
                dnsMs, connectMs, ttfbMs, totalMs, sslExpires, attempt);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Failure("Timeout");
        }
        catch (Exception ex) when (ex is HttpRequestException or SocketException or IOException)
        {
            return Failure(ex.InnerException?.Message ?? ex.Message);
        }

        CheckCompleted Failure(string error) => new(def.Name, def.Url, started, false, null, error,
            dnsMs, connectMs, ttfbMs, total.Elapsed.TotalMilliseconds, sslExpires, attempt);
    }
}
