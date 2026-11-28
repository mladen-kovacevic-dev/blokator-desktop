using System.Net;
using System.Net.Sockets;

public sealed class DnsProxy : IDisposable
{
    private readonly BlockRules _rules;
    private readonly IReadOnlyList<IPEndPoint> _upstreams;
    private readonly List<UdpClient> _listeners = [];
    private CancellationTokenSource? _cts;

    public DnsProxy(BlockRules rules, params IPAddress[] upstreams)
    {
        _rules = rules;
        _upstreams = (upstreams.Length > 0 ? upstreams : [IPAddress.Parse("1.1.1.1")])
            .Select(x => new IPEndPoint(x, 53))
            .ToArray();
    }

    public bool IsRunning => _cts is { IsCancellationRequested: false };

    public void Start(Action<string> log)
    {
        if (IsRunning)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listeners.Add(new UdpClient(new IPEndPoint(IPAddress.Loopback, 53)));

        var ipv6 = new UdpClient(AddressFamily.InterNetworkV6);
        ipv6.Client.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, true);
        ipv6.Client.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 53));
        _listeners.Add(ipv6);

        foreach (var listener in _listeners)
        {
            _ = Task.Run(() => ListenAsync(listener, log, _cts.Token));
        }
    }

    public async Task<bool> HealthCheckAsync()
    {
        using var client = new UdpClient(AddressFamily.InterNetwork);
        var query = DnsPacket.BuildQuery("example.com");
        await client.SendAsync(query, query.Length, new IPEndPoint(IPAddress.Loopback, 53));
        var receiveTask = client.ReceiveAsync();
        var completed = await Task.WhenAny(receiveTask, Task.Delay(2000));
        return completed == receiveTask && DnsPacket.IsSuccessfulAnswer(receiveTask.Result.Buffer);
    }

    public void Stop()
    {
        _cts?.Cancel();
        foreach (var listener in _listeners)
        {
            listener.Dispose();
        }
        _listeners.Clear();
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose() => Stop();

    private async Task ListenAsync(UdpClient listener, Action<string> log, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            UdpReceiveResult request;
            try
            {
                request = await listener.ReceiveAsync(token);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleAsync(listener, request, log, token), token);
        }
    }

    private async Task HandleAsync(UdpClient listener, UdpReceiveResult request, Action<string> log, CancellationToken token)
    {
        byte[] response;
        if (DnsPacket.TryReadQuestion(request.Buffer, out var question) && _rules.ShouldBlock(question.Domain, out var reason))
        {
            log($"Blocked {question.Domain} ({reason})");
            response = DnsPacket.CreateNxDomain(request.Buffer);
        }
        else if (DnsPacket.TryReadQuestion(request.Buffer, out question) && _rules.TryGetOverride(question.Domain, out var dnsOverride))
        {
            response = DnsPacket.CreateAddressResponse(request.Buffer, question, dnsOverride.Address);
        }
        else
        {
            response = await ForwardAsync(request.Buffer, token);
        }

        try
        {
            await listener.SendAsync(response, response.Length, request.RemoteEndPoint);
        }
        catch
        {
        }
    }

    private async Task<byte[]> ForwardAsync(byte[] message, CancellationToken token)
    {
        foreach (var upstream in _upstreams)
        {
            using var client = new UdpClient(upstream.AddressFamily);
            try
            {
                await client.SendAsync(message, message.Length, upstream);
                var receiveTask = client.ReceiveAsync(token).AsTask();
                var completed = await Task.WhenAny(receiveTask, Task.Delay(3000, token));
                if (completed == receiveTask && DnsPacket.IsResponse(receiveTask.Result.Buffer) && DnsPacket.GetResponseCode(receiveTask.Result.Buffer) != 2)
                {
                    return receiveTask.Result.Buffer;
                }
            }
            catch
            {
            }
        }

        return DnsPacket.CreateServFail(message);
    }
}
