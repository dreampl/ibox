using JackiVpn.Application.Connection;
using JackiVpn.Application.Subscriptions;
using JackiVpn.Domain.Profiles;
using JackiVpn.Domain.Settings;
using JackiVpn.Domain.Subscriptions;
using JackiVpn.Infrastructure.Persistence;
using JackiVpn.Security;
using JackiVpn.Subscriptions.Fetching;
using JackiVpn.Subscriptions.Parsing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace JackiVpn.IntegrationTests.Subscriptions;

public sealed class SubscriptionAdmissionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ibox-admission-" + Guid.NewGuid().ToString("N"));
    private readonly FakePasarGuard _panel = new();
    private readonly SafeHttpFetcher _fetcher = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private async Task<(SubscriptionService Service, SqliteSubscriptionRepository Subs, SqliteProfileRepository Profiles, ProxyProfile Profile)> Fixture()
    {
        Directory.CreateDirectory(_root);
        var db = new JackiDatabase(Path.Combine(_root, "app.db"));
        var protector = new DpapiSecretProtector();
        var subs = new SqliteSubscriptionRepository(db, protector);
        var profiles = new SqliteProfileRepository(db, protector);
        var service = new SubscriptionService(subs, profiles, () => _fetcher, new ConfigParserPipeline(), () => new AppSettings(), NullLogger.Instance,
            device: () => new DeviceIdentity("testdevice1234567890", "Windows", "1", "PC"));
        _panel.Head().Endpoint("sing_box", FakePasarGuard.SingBoxJson("Limited"), contentType: "application/json");
        var subscription = await service.AddAsync(_panel.BaseUrl, "Limited", SubscriptionProviderKind.PasarGuard, Ct);
        await subs.UpdateAsync(subscription with { Metadata = subscription.Metadata with { DeviceLimit = 2 }, SendDeviceId = true }, Ct);
        return (service, subs, profiles, (await profiles.GetBySubscriptionAsync(subscription.Id, Ct)).Single());
    }
    [Fact]
    public async Task Cached_configs_cannot_bypass_a_fresh_provider_device_refusal()
    {
        var f = await Fixture();
        _panel.Server.Reset();
        _panel.RefuseDevice("Device limit reached");
        var error = await Assert.ThrowsAsync<ConnectionException>(() => f.Service.AuthorizeConnectionAsync(f.Profile, Ct));
        Assert.Contains("device limit", error.Message);
        Assert.Equal(DeviceLimitState.LimitReached, (await f.Subs.GetAllAsync(Ct)).Single().DeviceLimit);
        Assert.Single(await f.Profiles.GetAllAsync(Ct));
    }
    [Fact]
    public async Task Releasing_a_slot_allows_a_fresh_check_instead_of_permanently_rejecting_the_device()
    {
        var f = await Fixture();
        var subscription = (await f.Subs.GetAllAsync(Ct)).Single();
        await f.Subs.UpdateAsync(subscription with { DeviceLimit = DeviceLimitState.LimitReached }, Ct);
        await f.Service.AuthorizeConnectionAsync(f.Profile, Ct);
        Assert.NotEqual(DeviceLimitState.LimitReached, (await f.Subs.GetAllAsync(Ct)).Single().DeviceLimit);
        Assert.Contains(_panel.RequestHeaders(), h => h.ContainsKey("x-hwid"));
    }
    [Fact]
    public async Task A_working_config_endpoint_does_not_bypass_an_unavailable_authorization_endpoint()
    {
        var f = await Fixture();
        _panel.Server.Reset();
        _panel.Head(status: 503).Endpoint("sing_box", FakePasarGuard.SingBoxJson("Limited"), contentType: "application/json");
        var error = await Assert.ThrowsAsync<ConnectionException>(() => f.Service.AuthorizeConnectionAsync(f.Profile, Ct));
        Assert.Contains("verify", error.Message);
        Assert.Single(await f.Profiles.GetAllAsync(Ct));
    }
    public void Dispose()
    {
        _panel.Dispose(); _fetcher.Dispose();
        try { if (Directory.Exists(_root)) { Directory.Delete(_root, true); } } catch (IOException) { }
    }
}
