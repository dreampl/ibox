using System.Diagnostics;
using System.Text.Json.Nodes;

namespace JackiVpn.Linux;

public sealed class BluetoothPhoneClient : IDisposable
{
    private Process? _process;
    public event Action<JsonObject>? Received;
    public void Start(string? address, bool includeText = false)
    {
        if(address is not null) { Dispose(); }
        var start = new ProcessStartInfo("python3") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "phone_ble.py"));
        start.ArgumentList.Add(address is null ? "--list" : "--connect"); if (address is not null) { start.ArgumentList.Add(address); }
        if(includeText) { start.ArgumentList.Add("--include-text"); }
        var process = Process.Start(start) ?? throw new InvalidOperationException("Python 3 could not start."); if(address is not null) { _process = process; }
        _ = ReadAsync(process,address is null);
    }
    private async Task ReadAsync(Process process,bool listing)
    {
        try
        {
            var errors = process.StandardError.ReadToEndAsync();
            while (await process.StandardOutput.ReadLineAsync() is { } line)
            {
                if (line.Length > 16384) { continue; }
                if (JsonNode.Parse(line) is JsonObject data && (listing || ReferenceEquals(_process, process))) { Received?.Invoke(data); }
            }
            await process.WaitForExitAsync(); await errors;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException) { }
        finally { if(listing) { process.Dispose(); } }
    }
    public void Dispose()
    {
        var process = _process; _process = null;
        if (process is null) { return; }
        try { if (!process.HasExited) { process.Kill(entireProcessTree: true); } }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        process.Dispose();
    }
}
