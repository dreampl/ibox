using System.Diagnostics;
using System.Text.Json;
using JackiVpn.Application.Privacy;

namespace JackiVpn.Linux;

public sealed class LinuxClaudeGuard : IClaudeNetworkGuard, IDisposable
{
    private Process? _helper;
    public async Task<string> ApplyAsync(bool enabled, bool connected, CancellationToken ct)
    {
        if(!OperatingSystem.IsLinux()) { if(!enabled) { return "Claude protection is off."; }throw new PlatformNotSupportedException("This protection backend requires Linux."); }
        var user=File.ReadLines("/etc/passwd").Select(x=>x.Split(':')).FirstOrDefault(x=>x.Length>=6 && x[0]==Environment.UserName);
        var persisted=user is not null && File.Exists("/etc/apparmor.d/ibox-claude-"+user[2]);
        if (!enabled && !persisted && _helper is not { HasExited: false }) { return "Claude protection is off."; }
        if(enabled && (!File.Exists("/sys/module/apparmor/parameters/enabled") || !File.ReadAllText("/sys/module/apparmor/parameters/enabled").Trim().StartsWith('Y')))
            throw new IOException("This Linux kernel has AppArmor disabled. Claude protection cannot be activated here.");
        if (_helper is not { HasExited: false })
        {
            var exe = Environment.ProcessPath ?? throw new IOException("The IBOX executable could not be found.");
            if (!LinuxPrivilege.RootOwned(exe) || !LinuxPrivilege.RootOwned(AppContext.BaseDirectory.TrimEnd('/')))
            { throw new IOException("Install the DEB before enabling Claude protection; the privileged helper requires a root-owned installation."); }
            var start = new ProcessStartInfo("pkexec") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { exe, "claude-guard-helper" } };
            _helper = Process.Start(start) ?? throw new IOException("Could not request AppArmor permission.");
            _ = _helper.StandardError.ReadToEndAsync(ct);
        }
        await _helper.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new Request(enabled, connected)).AsMemory(), ct).ConfigureAwait(false);
        await _helper.StandardInput.FlushAsync(ct).ConfigureAwait(false);
        var reply = await _helper.StandardOutput.ReadLineAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(45), ct).ConfigureAwait(false)
            ?? throw new IOException("AppArmor protection was not authorized or the helper stopped.");
        return JsonSerializer.Deserialize<string>(reply) ?? throw new IOException("Invalid protection response.");
    }
    public void Dispose() { _helper?.StandardInput.Dispose(); _helper?.Dispose(); }
    private sealed record Request(bool Enabled, bool Connected);

    internal static string BuildPolicy(string uid,string home,bool block)
    {
        if(!uint.TryParse(uid,out _) || !home.StartsWith('/') || home.IndexOfAny(new[] { '\n','\r','\0','*','?','[',']','{','}','"' })>=0)
            throw new ArgumentException("Invalid AppArmor profile identity.");
        var attachment="\""+home.Replace("\\","\\\\",StringComparison.Ordinal)+"/.local/share/claude/versions/*\"";
        return $"profile ibox-claude-{uid} {attachment} flags=(attach_disconnected) {{\n file,\n /** ix,\n capability,\n network,\n unix,\n signal,\n ptrace,\n"+(block?" deny network inet,\n deny network inet6,\n":"")+"}\n";
    }

    public static async Task<int> HelperAsync()
    {
        var uid = Environment.GetEnvironmentVariable("PKEXEC_UID");
        if (!Environment.IsPrivilegedProcess || !uint.TryParse(uid, out _)) { return 2; }
        var home = File.ReadLines("/etc/passwd").Select(x => x.Split(':')).FirstOrDefault(x => x.Length >= 6 && x[2] == uid)?[5];
        if (home is null || !Path.IsPathFullyQualified(home)) { return 2; }
        var parser = new[] { "/sbin/apparmor_parser", "/usr/sbin/apparmor_parser" }.FirstOrDefault(File.Exists);
        var kernelEnabled=File.Exists("/sys/module/apparmor/parameters/enabled") && File.ReadAllText("/sys/module/apparmor/parameters/enabled").Trim().StartsWith('Y');
        var name = "ibox-claude-" + uid;
        var persistent = "/etc/apparmor.d/" + name;
        Directory.CreateDirectory("/run/jackivpn");
        var temporary = "/run/jackivpn/" + name + ".profile";
        string Policy(bool block)=>BuildPolicy(uid!,home,block);
        async Task Load(bool block)
        {
            await File.WriteAllTextAsync(temporary, Policy(block)).ConfigureAwait(false);
            var start = new ProcessStartInfo(parser??throw new IOException("AppArmor parser is not installed.")) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "-r", "-W", temporary } };
            using var process = Process.Start(start) ?? throw new IOException("AppArmor parser could not start.");
            var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().ConfigureAwait(false); await Task.WhenAll(output, error).ConfigureAwait(false);
            if (process.ExitCode != 0) { throw new IOException("AppArmor could not apply Claude protection. Check that AppArmor is enabled on this Linux system."); }
        }
        var armed = false;bool? lastConnected=null;
        using var input = new StreamReader(Console.OpenStandardInput());
        try
        {
            while (await input.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (line.Length > 1024) { return 2; }
                var request = JsonSerializer.Deserialize<Request>(line) ?? throw new IOException("Invalid protection request.");
                if (request.Enabled)
                {
                    if(!kernelEnabled) { throw new IOException("This Linux kernel has AppArmor disabled."); }
                    if(!armed)
                    {
                        await File.WriteAllTextAsync(persistent, Policy(true)).ConfigureAwait(false);
                        File.SetUnixFileMode(persistent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
                    }
                    if(!armed || lastConnected!=request.Connected) { await Load(!request.Connected).ConfigureAwait(false); }
                    armed = true;lastConnected=request.Connected;
                    Console.WriteLine(JsonSerializer.Serialize(request.Connected
                        ? "Claude protection enabled · VPN connected. CLI: jackivpn claude. Previously running unconfined apps need a restart."
                        : "Claude protection enabled · network blocked for protected Claude processes. CLI: jackivpn claude. Previously running unconfined apps need a restart."));
                }
                else
                {
                    if(kernelEnabled) { await Load(false).ConfigureAwait(false); }
                    File.Delete(persistent); armed = false;
                    Console.WriteLine(JsonSerializer.Serialize("Claude protection is off."));
                }
                await Console.Out.FlushAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { await Console.Error.WriteLineAsync(ex.Message).ConfigureAwait(false); return 1; }
        finally { if (armed) { try { await Load(true).ConfigureAwait(false); } catch (IOException) { } } }
        return 0;
    }

    public static async Task<int> LaunchAsync(string[] args)
    {
        var start = new ProcessStartInfo("/usr/bin/id", ["-u"]) { UseShellExecute = false, RedirectStandardOutput = true };
        using var id = Process.Start(start) ?? throw new IOException("Could not identify the local user.");
        var uid = (await id.StandardOutput.ReadToEndAsync().ConfigureAwait(false)).Trim(); await id.WaitForExitAsync().ConfigureAwait(false);
        if (!uint.TryParse(uid, out _)) { return 2; }
        var launch = new ProcessStartInfo("aa-exec") { UseShellExecute = false, ArgumentList = { "-p", "ibox-claude-" + uid, "--", "claude" } };
        foreach (var arg in args) { launch.ArgumentList.Add(arg); }
        using var process = Process.Start(launch) ?? throw new IOException("AppArmor launcher is not installed.");
        await process.WaitForExitAsync().ConfigureAwait(false); return process.ExitCode;
    }
}
