using System.Threading;
using System.Threading.Tasks;
using JackiVpn.Application.Privacy;
using JackiVpn.Ipc;

namespace JackiVpn.Desktop.Services;

public sealed class WindowsClaudeGuard(ServiceControl service) : IClaudeNetworkGuard
{
    public async Task<string> ApplyAsync(bool enabled, bool connected, CancellationToken ct)
    {
        await using var client = await service.ConnectNewClientAsync(ct).ConfigureAwait(false);
        var reply = await client.SendAsync(IpcMethods.ClaudeGuard, IpcFraming.ToElement(new ClaudeGuardRequest(enabled, connected)), ct).ConfigureAwait(false);
        return IpcFraming.FromElement<string>(reply.Payload);
    }
}
