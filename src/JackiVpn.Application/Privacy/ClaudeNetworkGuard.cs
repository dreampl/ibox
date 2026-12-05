using JackiVpn.Application.Settings;
using JackiVpn.Domain.Connection;

namespace JackiVpn.Application.Privacy;

public interface IClaudeNetworkGuard
{
    Task<string> ApplyAsync(bool enabled, bool connected, CancellationToken ct);
}

public sealed class ClaudeNetworkGuard(SettingsStore settings, Func<ConnectionState> state, IClaudeNetworkGuard platform) : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _gate=new(1,1);
    public string Status { get; private set; } = "Claude protection is off.";
    public event EventHandler? Changed;
    private volatile bool _held, _sawDisconnected;
    public void Observe(ConnectionState current)
    {
        if(current!=ConnectionState.Connected) { _sawDisconnected=true; }
        else if(_sawDisconnected) { _held=false;_sawDisconnected=false; }
    }
    public async Task BlockBeforeStopAsync(CancellationToken ct)
    {
        if(!Enabled) { return; }
        _held=true;_sawDisconnected=state()!=ConnectionState.Connected;await RefreshAsync(ct).ConfigureAwait(false);
    }
    public bool Enabled=>settings.Current.KillSwitch.ClaudeOfflineBlock;
    public void Start()=>_ = RunAsync(_stop.Token);
    public async Task RefreshAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var message=await platform.ApplyAsync(Enabled,state()==ConnectionState.Connected && !_held,ct).ConfigureAwait(false);
            if(Status!=message) { Status=message;Changed?.Invoke(this,EventArgs.Empty); }
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested) { throw; }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            Status="Claude protection could not be confirmed: "+Security.SecretRedactor.Redact(ex.Message);Changed?.Invoke(this,EventArgs.Empty);
        }
        finally { _gate.Release(); }
    }
    private async Task RunAsync(CancellationToken ct)
    {
        var wasEnabled=false;var first=true;
        while(!ct.IsCancellationRequested)
        {
            try
            {
                if(Enabled || wasEnabled || first) { await RefreshAsync(ct).ConfigureAwait(false); }
                wasEnabled=Enabled;first=false;
                await Task.Delay(TimeSpan.FromSeconds(2),ct).ConfigureAwait(false);
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested) { return; }
        }
    }
    public void Dispose() { _stop.Cancel();if(platform is IDisposable disposable) { disposable.Dispose(); }_stop.Dispose(); }
}
