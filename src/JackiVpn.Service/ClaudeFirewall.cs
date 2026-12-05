using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using JackiVpn.Ipc;
using Microsoft.Win32;

namespace JackiVpn.Service;

internal static class ClaudeFirewall
{
    private sealed record Lease(IpcClientContext Owner, bool Connected, DateTimeOffset Seen);
    private static readonly Dictionary<string, Lease> Leases = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static Task? _watch;

    public static async Task<string> ApplyAsync(IpcClientContext owner, bool enabled, bool connected, CancellationToken ct)
    {
        var sid = owner.UserSid?.Value ?? throw new IpcHandlerException(IpcErrorCodes.BadRequest, "Missing client identity.");
        await Gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (enabled) { Leases[sid] = new(owner, connected, DateTimeOffset.UtcNow); }
            else { Leases.Remove(sid); }
            var count = await ReconcileAsync(sid, owner, enabled && !connected, ct).ConfigureAwait(false);
            _watch ??= Task.Run(WatchAsync);
            if (!enabled) { return "Claude protection is off."; }
            if (count == 0) { return "Claude protection requested; no supported Claude executable was found. Shared external Node runtimes are not blocked."; }
            return connected ? "Claude protection ON · VPN connected." : $"Claude protection ON · {count} Claude executables blocked without VPN. External shared Node runtimes are outside this rule set.";
        }
        finally { Gate.Release(); }
    }

    private static async Task WatchAsync()
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            await Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                foreach (var (sid, lease) in Leases.ToArray())
                {
                    var alive = false;
                    try { using var process = Process.GetProcessById(lease.Owner.ProcessId); alive = !process.HasExited; }
                    catch (ArgumentException) { }
                    var blocked = !alive || !lease.Connected || DateTimeOffset.UtcNow - lease.Seen > TimeSpan.FromSeconds(6);
                    await ReconcileAsync(sid, lease.Owner, blocked, CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
            finally { Gate.Release(); }
        }
    }

    private static Task<int> ReconcileAsync(string sid, IpcClientContext owner, bool block, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var paths=Discover(owner);var group="IBOX-Claude-"+sid;
        var policyType=Type.GetTypeFromProgID("HNetCfg.FwPolicy2")??throw new IOException("Windows Firewall is unavailable.");
        dynamic policy=Activator.CreateInstance(policyType)??throw new IOException("Windows Firewall is unavailable.");
        if(block)
        {
            var active=(int)policy.CurrentProfileTypes;
            foreach(var profile in new[] { 1,2,4 })
                if((active & profile)!=0 && !(bool)policy.FirewallEnabled[profile]) { throw new IOException("Windows Firewall is disabled for an active network. Claude protection is not confirmed."); }
        }
        dynamic rules=policy.Rules;
        var existing=new HashSet<string>(StringComparer.Ordinal);
        foreach(dynamic rule in (System.Collections.IEnumerable)rules)
        {
            if((string?)rule.Grouping!=group) { continue; }
            var name=(string)rule.Name;
            existing.Add(name);
        }
        if(!block)
        {
            foreach(var name in existing) { rules.Remove(name); }
            return Task.FromResult(paths.Count);
        }
        foreach(var path in paths)
        {
            var name="IBOX-Claude-"+Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sid+"\n"+path)))[..24];
            if(existing.Contains(name)) { continue; }
            var type=Type.GetTypeFromProgID("HNetCfg.FWRule")??throw new IOException("Windows Firewall rules are unavailable.");
            dynamic rule=Activator.CreateInstance(type)??throw new IOException("Could not create a Windows Firewall rule.");
            rule.Name=name;rule.Grouping=group;rule.Description="IBOX: block Claude without a verified VPN connection.";
            rule.ApplicationName=path;rule.Direction=2;rule.Action=0;rule.Enabled=true;rule.Profiles=int.MaxValue;rule.InterfaceTypes="All";
            rules.Add(rule);
        }
        return Task.FromResult(paths.Count);
    }

    private static HashSet<string> Discover(IpcClientContext owner)
    {
        using var profile = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + owner.UserSid?.Value);
        var home = Environment.ExpandEnvironmentVariables(profile?.GetValue("ProfileImagePath") as string ?? "");
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Path.IsPathFullyQualified(home)) { return result; }
        var roots = new List<string> { Path.Combine(home, "AppData", "Roaming", "Claude"), Path.Combine(home, "AppData", "Local", "Programs", "Claude"), Path.Combine(home, ".local", "share", "claude"), Path.Combine(home, ".claude", "local") };
        var packages=Path.Combine(home,"AppData","Local","Packages");
        if(Directory.Exists(packages))
            roots.AddRange(Directory.EnumerateDirectories(packages,"Claude_*").Select(p=>Path.Combine(p,"LocalCache","Roaming","Claude")));
        roots.Add(Path.Combine(home,"AppData","Local","Claude"));
        var native = Path.Combine(home, ".local", "bin", "claude.exe"); if (File.Exists(native)) { result.Add(native); }
        var store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        try { if (Directory.Exists(store)) { roots.AddRange(Directory.EnumerateDirectories(store, "Claude_*")); } }
        catch (UnauthorizedAccessException) { }
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var path in Directory.EnumerateFiles(root, "*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 6, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })) { result.Add(path); }
        }
        return result;
    }
}
