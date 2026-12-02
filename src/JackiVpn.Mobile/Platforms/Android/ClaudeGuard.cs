using Android.Content;
using Android.Content.PM;
using JackiVpn.Application.Privacy;
using JackiVpn.Domain.Connection;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Platforms.Android;

public sealed class AndroidClaudeGuard(Context context, MobileServices services) : IClaudeNetworkGuard
{
    public const string Package = "com.anthropic.claude";
    public async Task<string> ApplyAsync(bool enabled, bool connected, CancellationToken ct)
    {
        if (!enabled)
        {
            if (JackiVpnService.Current?.ClaudeHolding == true) { JackiVpnService.Current.CloseTunnel(); JackiVpnService.Stop(context); }
            return "Claude protection is off.";
        }
        try { context.PackageManager!.GetApplicationInfo(Package, 0); }
        catch (PackageManager.NameNotFoundException) { return "Claude protection enabled; the Claude Android app is not installed."; }
        if (connected && services.Settings.Current.Connection.Mode == ConnectionMode.Tun)
        { return JackiVpnService.Current?.CapturesClaude==true ? "Claude protection ON | VPN connected." : "Claude protection is not active for this split tunnel. Reconnect the VPN."; }
        if (services.Orchestrator.State is not (ConnectionState.Disconnected or ConnectionState.Faulted or ConnectionState.Connected))
        { return "Claude protection ON | connection changing."; }
        if (global::Android.Net.VpnService.Prepare(context) is not null)
        { return "Claude protection needs Android VPN permission; it is not active."; }
        var service = await JackiVpnService.EnsureStartedAsync(context, TimeSpan.FromSeconds(8), ct).ConfigureAwait(false);
        service.HoldClaude();
        return "Claude protection ON | Claude internet access is blocked. Other apps stay online.";
    }
}
