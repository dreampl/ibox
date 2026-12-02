using JackiVpn.Application.Privacy;
using JackiVpn.Application.Settings;
using JackiVpn.Domain.Abstractions;
using JackiVpn.Domain.Connection;
using JackiVpn.Domain.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace JackiVpn.UnitTests.Application;

public sealed class ClaudeGuardTests
{
    private sealed class Repository : ISettingsRepository
    {
        public Task<AppSettings> LoadAsync(CancellationToken ct) => Task.FromResult(new AppSettings());
        public Task SaveAsync(AppSettings settings, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Backend : IClaudeNetworkGuard
    {
        public (bool Enabled, bool Connected)? Last { get; private set; }
        public bool Fail { get; set; }
        public Task<string> ApplyAsync(bool enabled, bool connected, CancellationToken ct)
        {
            if (Fail) { throw new IOException("Permission denied"); }
            Last = (enabled, connected);
            return Task.FromResult(enabled ? connected ? "Protected and connected" : "Blocked" : "Off");
        }
    }
    [Theory]
    [InlineData(ConnectionState.Connected, true)]
    [InlineData(ConnectionState.Disconnected, false)]
    [InlineData(ConnectionState.Preparing, false)]
    [InlineData(ConnectionState.Connecting, false)]
    [InlineData(ConnectionState.Reconnecting, false)]
    [InlineData(ConnectionState.Faulted, false)]
    public async Task Only_a_verified_connection_opens_the_guard(ConnectionState state, bool allowed)
    {
        var settings = new SettingsStore(new Repository(), NullLogger.Instance);
        settings.Update(s => s with { KillSwitch = s.KillSwitch with { ClaudeOfflineBlock = true } });
        var backend = new Backend();
        using var guard = new ClaudeNetworkGuard(settings, () => state, backend);
        await guard.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.Equal((true, allowed), backend.Last);
        Assert.Equal(allowed ? "Protected and connected" : "Blocked", guard.Status);
    }
    [Fact]
    public async Task Disabled_is_the_default_and_errors_never_claim_success()
    {
        var settings = new SettingsStore(new Repository(), NullLogger.Instance);
        var backend = new Backend();
        using var guard = new ClaudeNetworkGuard(settings, () => ConnectionState.Disconnected, backend);
        Assert.False(guard.Enabled);
        await guard.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.Equal((false, false), backend.Last);
        backend.Fail = true;
        await guard.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.Contains("could not be confirmed", guard.Status);
        Assert.Contains("Permission denied", guard.Status);
    }
    [Fact]
    public async Task Disconnect_blocks_before_the_old_connected_status_can_reopen_access()
    {
        var settings = new SettingsStore(new Repository(), NullLogger.Instance);
        settings.Update(s => s with { KillSwitch = s.KillSwitch with { ClaudeOfflineBlock = true } });
        var state = ConnectionState.Connected;
        var backend = new Backend();
        using var guard = new ClaudeNetworkGuard(settings, () => state, backend);
        await guard.BlockBeforeStopAsync(TestContext.Current.CancellationToken);
        await guard.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.Equal((true, false), backend.Last);
        state = ConnectionState.Disconnected; guard.Observe(state);
        state = ConnectionState.Connected; guard.Observe(state);
        await guard.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.Equal((true, true), backend.Last);
    }
}
