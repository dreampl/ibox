using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace JackiVpn.Linux.UiTests;

internal sealed class GroupSubscriptionFixture : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _run;
    public ConcurrentDictionary<string, int> Requests { get; } = new();
    public string Url(string group) => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/{group}";

    public GroupSubscriptionFixture()
    {
        _listener.Start();
        _run = Task.Run(RunAsync);
    }

    private async Task RunAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var first = await reader.ReadLineAsync(_stop.Token);
                if (first is null) { continue; }
                while (await reader.ReadLineAsync(_stop.Token) is { Length: > 0 }) { }
                var path = first.Split(' ')[1].Trim('/');
                Requests.AddOrUpdate(path, 1, (_, n) => n + 1);
                var body = Encoding.UTF8.GetBytes($"vless://11111111-2222-4333-8444-555555555555@{path}.invalid:443?security=tls#{path}");
                var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header, _stop.Token);
                if (!first.StartsWith("HEAD ", StringComparison.Ordinal)) { await stream.WriteAsync(body, _stop.Token); }
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) when (_stop.IsCancellationRequested) { }
    }

    public ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        _run.GetAwaiter().GetResult();
        _stop.Dispose();
        return ValueTask.CompletedTask;
    }
}
