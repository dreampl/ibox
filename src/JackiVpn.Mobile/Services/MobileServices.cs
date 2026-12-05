using JackiVpn.Application.Connection;
using JackiVpn.Application.Health;
using JackiVpn.Application.Notifications;
using JackiVpn.Application.Profiles;
using JackiVpn.Application.Routing;
using JackiVpn.Application.Sessions;
using JackiVpn.Application.Settings;
using JackiVpn.Application.Subscriptions;
using JackiVpn.Cores.Engines;
using JackiVpn.Cores.Hosting;
using JackiVpn.Domain.Settings;
using JackiVpn.Infrastructure.Logging;
using JackiVpn.Infrastructure.Persistence;
using JackiVpn.Mobile.Platforms.Android;
using JackiVpn.Routing;
using JackiVpn.Security;
using JackiVpn.Subscriptions.Fetching;
using JackiVpn.Subscriptions.Parsing;
using Microsoft.Extensions.Logging;

namespace JackiVpn.Mobile.Services;

/// <summary>
/// Composition root of the Android app. The same application core as Windows (parsing, PasarGuard, smart
/// selection, handshake tuning, orchestrator); only the platform edges differ: Android Keystore for secrets,
/// VpnService + tun2socks for capture, and the core executable shipped inside the APK.
/// </summary>
public sealed class MobileServices : IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly RedactingFileLoggerProvider _logProvider;
    private readonly SafeHttpFetcher _fetcher;
    private AndroidNetworkMonitor? _network;

    public MobileServices(global::Android.Content.Context context)
    {
        Instance = this;
        Context = context;
        DataDir = FileSystem.AppDataDirectory;
        LogsDir = Path.Combine(DataDir, "logs");
        foreach (var dir in new[] { LogsDir, Path.Combine(DataDir, "state"), Path.Combine(DataDir, "rulesets"), Path.Combine(DataDir, "run") })
        {
            Directory.CreateDirectory(dir);
        }

        LogBuffer = new LogBuffer(3000);
        _logProvider = new RedactingFileLoggerProvider(new LoggingOptions { Directory = LogsDir, FilePrefix = "android" }, LogBuffer);
        LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(_logProvider).AddProvider(new LogcatLoggerProvider()));
        Logger = LoggerFactory.CreateLogger("JackiVpn.Android");

        Database = new JackiDatabase(Path.Combine(DataDir, "jackivpn.db"));
        var protector = new AndroidKeystoreSecretProtector();
        Profiles = new SqliteProfileRepository(Database, protector);
        Ibox = new Application.Account.IboxServices(DataDir, protector, LoggerFactory.CreateLogger("JackiVpn.Account"));
        Subscriptions = new SqliteSubscriptionRepository(Database, protector);
        HealthHistory = new SqliteHealthHistoryRepository(Database);
        ConnectionHistory = new SqliteConnectionHistoryRepository(Database);
        Settings = new SettingsStore(new SqliteSettingsRepository(Database), LoggerFactory.CreateLogger("JackiVpn.Settings"));
        Func<AppSettings> settings = () => Settings.Current;

        Catalog = AndroidCores.CreateCatalog(context, DataDir);
        SingBox = new SingBoxCoreEngine(Catalog, LoggerFactory.CreateLogger<SingBoxCoreEngine>());
        Xray = new XrayCoreEngine(Catalog, LoggerFactory.CreateLogger<XrayCoreEngine>());
        var workDir = Path.Combine(DataDir, "run");

        Notifications = new NotificationService(new AndroidNotificationSink(context), () => Settings.Current.Notifications, LoggerFactory.CreateLogger("JackiVpn.Notifications"));
        Disconnects = new DisconnectTracker();
        Insights = new InsightStore(Path.Combine(DataDir, "state", "insights.json"));
        Func<string> networkKey = () => AndroidNetworkKey.Current(context);
        Tuner = new ConnectionTuner(Catalog, SingBox, Xray, HealthHistory, Insights, settings, workDir, LoggerFactory.CreateLogger("JackiVpn.Tuning")) { NetworkKey = networkKey };
        Health = new HealthCheckService(Catalog, SingBox, Xray, HealthHistory, settings, Disconnects.Recent, workDir, LoggerFactory.CreateLogger("JackiVpn.Health"))
        {
            PrepareProfile = Tuner.PrepareForProbe,
        };
        Workplace = new Application.Workplace.WorkplaceService(new AndroidNetworkFacts(context), settings, LoggerFactory.CreateLogger("JackiVpn.Workplace"));
        // The app's own sockets are excluded from the VPN on Android, so direct probing works while connected too.
        Rescue = new Application.Connectivity.EndpointRescue(Tuner, Insights, settings, networkKey, LoggerFactory.CreateLogger("JackiVpn.Rescue"));
        DnsFinder = new Application.Connectivity.DnsFinder(Path.Combine(DataDir, "state", "dns-choice.json"), networkKey, LoggerFactory.CreateLogger("JackiVpn.Dns"))
        {
            Extra = () => Settings.Current.Dns.Custom.Select(Application.Connectivity.DnsCandidate.From),
        };
        LiveProbe = new HttpLiveProbe();
        SpeedTest = new SpeedTestService();

        Parser = new ConfigParserPipeline();
        _fetcher = new SafeHttpFetcher();
        SubscriptionService = new SubscriptionService(Subscriptions, Profiles, () => _fetcher, Parser, settings, LoggerFactory.CreateLogger("JackiVpn.Subscriptions"), Notifications,
            device: () => Settings.Current.Device.Hwid is { } hwid
                ? new Domain.Subscriptions.DeviceIdentity(hwid, "Android", global::Android.OS.Build.VERSION.Release ?? string.Empty, PhoneModel)
                : null);
        ProfileService = new ProfileService(Profiles, Parser);
        DualVpn = new Application.Workplace.SecondVpnService(Settings, Profiles, protector, null, LoggerFactory.CreateLogger("JackiVpn.DualVpn"));
        AccountTransfer = new Application.Accounts.AccountTransfer(Settings, Profiles, Subscriptions, SubscriptionService, DualVpn, null, "Android", LoggerFactory.CreateLogger("JackiVpn.Accounts"));
        RuleSets = new RuleSetManager(Path.Combine(DataDir, "rulesets"), new RuleSetDownloader(() => _fetcher), LoggerFactory.CreateLogger("JackiVpn.RuleSets"))
        {
            SeedDirectory = Path.Combine(DataDir, "rulesets-seed"),
        };

        var plans = new SessionPlanFactory(Catalog);
        var sessionLogger = LoggerFactory.CreateLogger("JackiVpn.Session");
        Background = new Application.Background.BackgroundPolicy(new AndroidDeviceConditions(context), UserBusy, LoggerFactory.CreateLogger("JackiVpn.Background"));
        SubscriptionService.Background = Background;
        Orchestrator = new ConnectionOrchestrator(new OrchestratorDependencies
        {
            Background = Background,
            Settings = settings,
            Profiles = Profiles,
            Subscriptions = Subscriptions,
            History = ConnectionHistory,
            Health = Health,
            RuleSets = RuleSets,
            Tuner = Tuner,
            Insights = Insights,
            Notifications = Notifications,
            LiveProbe = LiveProbe,
            Disconnects = Disconnects,
            Logger = LoggerFactory.CreateLogger("JackiVpn.Connection"),
            NetworkKey = networkKey,
            Traffic = () => Traffic?.CurrentPolicy(),
            DualOnlyTraffic = () => Traffic?.CurrentPolicy(dualOnly: true),
            AuthorizeProfile = SubscriptionService.AuthorizeConnectionAsync,
            BeforeBackendStop = ct=>ClaudeGuard?.BlockBeforeStopAsync(ct)??Task.CompletedTask,
            BeforeMainConnect = ct => DualVpn.PrepareMainAsync(ct),
            Limits = () => Traffic?.CurrentLimits() ?? Domain.Usage.TrafficLimits.None,
            Rescue = Rescue,
            BestDns = () => DnsFinder.BestForNetwork(),
            // Tun = VPN (all or selected apps); SystemProxy = proxy-only mode (no VPN).
            BackendFactory = mode => new AndroidVpnBackend(
                plans,
                SingBox,
                Xray,
                () => new SupervisorRunner(new CoreSupervisor(Catalog, SingBox, Xray, workDir, sessionLogger)),
                context,
                () => IsBackground,
                sessionLogger,
                proxyOnly: mode == Domain.Connection.ConnectionMode.SystemProxy),
        });
        _fetcher.IsTunnelAddress = Application.Connectivity.TunnelAddresses.FakeIp(settings, Orchestrator);
        JackiVpnService.Revoked += (_, _) => _ = Orchestrator.DisconnectAsync();
        Orchestrator.NetworkChanged += (_, _) =>
        {
            _ = SubscriptionService.RefreshAfterNetworkChangeAsync(Lifetime);
            _ = Task.Run(Workplace.Refresh);
            SearchDnsIfNeeded();
        };

        UsageBook = new Application.Usage.UsageBook(Path.Combine(DataDir, "state", "usage.json"));
        Application.Usage.UsageMonitor? usage = null;
        // Android counts tunnelled bytes twice (tun0 and the real network): the core's own totals are taken off.
        var nics = new AndroidNicCounters(() => usage is null ? (0, 0) : (usage.CoreDownTotal, usage.CoreUpTotal));
        usage = new Application.Usage.UsageMonitor(UsageBook, nics, Orchestrator.GetConnectionsAsync, settings, Notifications, LoggerFactory.CreateLogger("JackiVpn.Usage"))
        {
            Interval = TimeSpan.FromSeconds(3),
            Pace = i => Background.PowerSaver ? i * 2 : i,
            Persian = () => Localization.L.IsPersian,
            WorkplaceDailyCapMb = () => Workplace.Active?.Rules.DailyCapMb ?? 0,
            InternalDomains = () => Workplace.Active?.InternalDomains ?? [],
        };
        Usage = usage;
        // No per-app process names on Android (one VPN process carries every app): domain and class rules only.
        Traffic = new Application.Traffic.TrafficController(Orchestrator, settings, Workplace, Usage, LoggerFactory.CreateLogger("JackiVpn.Traffic")) { ProcessAware = false };
        // Only while the app is on screen: the banner is the only consumer.
        Amnezia = new Application.Amnezia.AmneziaWatcher(
            _ => Task.FromResult(!IsBackground && Platforms.Android.AmneziaAndroid.TunnelUp(Context)),
            () => !Domain.Connection.ConnectionStateRules.IsIdle(Orchestrator.State),
            async ct => (await Profiles.GetAllAsync(ct).ConfigureAwait(false)).Select(p => p.Server),
            ct => Application.Amnezia.AmneziaWatcher.TraceEgressAsync(Settings.Current.Probe, ct));
        DualVpn.Changed += (_, _) => _ = Traffic.SettingsChangedAsync();
        Traffic.DetectDual = DualVpn.Detect;
        DualVpn.Attach(Orchestrator);
        RoutingWatcher = new Application.Routing.RoutingWatcher(Settings, Orchestrator, LoggerFactory.CreateLogger("JackiVpn.Routing"));
        // Opt-in automations (Settings › Automations): started and stopped to follow the settings.
        Automations = new Application.Automations.AutomationManager(new Application.Automations.AppAutomationEnvironment(
            Settings, Orchestrator, Health, SubscriptionService, Profiles, Subscriptions,
            (c, t, m) => Notifications.Notify(c, t, m),
#if ANDROID
            Platforms.Android.AndroidNetworkInfo.Current
#else
            null
#endif
            ));
        Automations.Apply(Settings.Current.Automations);
        Settings.Changed += (_, s) => Automations.Apply(s.Automations);
        var updateLog = LoggerFactory.CreateLogger("JackiVpn.Updates");
        Updates = new Infrastructure.Updates.UpdateMonitor(new Infrastructure.Updates.AppUpdateService(updateLog), () => Settings.Current.Updates,
            Version.TryParse(AppInfo.Current.VersionString, out var v) ? v : new Version(0, 0, 0), "android", CurrentAbi, updateLog)
        {
            WaitForUpkeep = ct => Background.WaitUntilAllowedAsync(Application.Background.BackgroundWork.Upkeep, ct),
        };
        ClaudeGuard=new Application.Privacy.ClaudeNetworkGuard(Settings,()=>Orchestrator.State,new AndroidClaudeGuard(context,this));
        ClaudeGuard.Start();
        Orchestrator.StatusChanged+=(_,status)=>ClaudeGuard.Observe(status.State);
        Activity = new ActivityMonitor(this);
        Orchestrator.StatusChanged += (_, st) => StatusSurfaces.Update(context, st);

        // Android gives apps no way to change the time zone: only the "already on our servers" check runs here.
        Privacy = new Application.Privacy.PrivacyFeatures(
            Orchestrator,
            null,
            new Application.Privacy.OurServerDetector(
                ct => Application.Privacy.OurServerDetector.LookupPublicIpAsync(Settings.Current.Probe, ct),
                async ct => Application.Privacy.OurServerDetector.KnownIps(Insights, await Profiles.GetAllAsync(ct).ConfigureAwait(false)),
                Application.Privacy.OurServerDetector.ForeignTunnelUp,
                () => Settings.Current,
                LoggerFactory.CreateLogger("JackiVpn.Privacy")));
        Settings.Changed += (_, _) => Privacy.OnSettingsChanged();
    }

    /// <summary>The "already on our servers through another app / the router" check (no time zone change on Android).</summary>
    public Application.Privacy.PrivacyFeatures Privacy { get; }

    /// <summary>The APK flavour this process runs (the update feed has one APK per ABI).</summary>
    public static string CurrentAbi => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture switch
    {
        System.Runtime.InteropServices.Architecture.Arm64 => "arm64-v8a",
        System.Runtime.InteropServices.Architecture.Arm => "armeabi-v7a",
        _ => "x86_64",
    };

    public Infrastructure.Updates.UpdateMonitor Updates { get; }

    public ActivityMonitor Activity { get; }

    public Application.Workplace.WorkplaceService Workplace { get; }

    /// <summary>The second VPN (Dual VPN); on Android only a server route (one VPN app at a time).</summary>
    public Application.Workplace.SecondVpnService DualVpn { get; }

    /// <summary>Account export/import (.ibox) between Windows, Linux and Android.</summary>
    public Application.Accounts.AccountTransfer AccountTransfer { get; }

    /// <summary>IBOX account (Telegram): subscription management and music (its player is also an INowPlayingSource).</summary>
    public Application.Account.IboxServices Ibox { get; }

    /// <summary>Adds the Telegram account's subscriptions after sign-in.</summary>
    public Application.Account.AccountSubscriptionImport AccountImport { get; private set; } = null!;
    public Application.Connectivity.EndpointRescue Rescue { get; }
    public Application.Connectivity.DnsFinder DnsFinder { get; }

    /// <summary>Looks for the best DNS of a network not searched in the last day (the app itself is outside the VPN).</summary>
    public void SearchDnsIfNeeded()
    {
        if (DnsFinder.NeedsSearch())
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), Lifetime).ConfigureAwait(false);
                    await DnsFinder.SearchAsync(Lifetime).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            });
        }
    }
    public Application.Usage.UsageBook UsageBook { get; }
    public Application.Usage.UsageMonitor Usage { get; }
    public Application.Traffic.TrafficController Traffic { get; }

    /// <summary>Notices AmneziaVPN connected (to one of our servers) while IBOX is idle.</summary>
    public Application.Amnezia.AmneziaWatcher Amnezia { get; }

    /// <summary>Applies routing changes to the running connection.</summary>
    public Application.Routing.RoutingWatcher RoutingWatcher { get; }

    public Application.Automations.AutomationManager Automations { get; }

    /// <summary>"Samsung SM-S911B" — shown to the user's own panel and devices, never the device's user name.</summary>
    public static string PhoneModel => global::Android.OS.Build.Manufacturer + " " + global::Android.OS.Build.Model;

    /// <summary>The app is in the background or the screen is off (battery saving).</summary>
    public bool IsBackground { get; private set; }

    /// <summary>When the app's own work may run: power saver, metered network, background, the user's traffic.</summary>
    public Application.Background.BackgroundPolicy Background { get; }

    /// <summary>A game or stream is on, or the tunnel is busy carrying the user's traffic: maintenance waits.</summary>
    private bool UserBusy()
    {
        var s = Orchestrator.Status;
        return s.State == Domain.Connection.ConnectionState.Connected
            && (Domain.Connection.ActivityRules.IsQuiet(s.Activity) || (s.Traffic?.DownloadBytesPerSecond ?? 0) > ConnectionOrchestrator.BusyBytesPerSecond);
    }

    public void SetForeground(bool foreground)
    {
        IsBackground = !foreground;
        Background.Hidden = !foreground;
        Background.Refresh();
        Orchestrator.SetBackground(!foreground);
        // Battery: usage is sampled every 15 s and orbs stop drawing while nobody looks.
        Usage.Interval = TimeSpan.FromSeconds(foreground ? 3 : 15);
        Controls.OrbView.AppVisible = foreground;
        Controls.PowerButton.AppVisible = foreground;
    }

    /// <summary>The services, also from components Android starts on its own (widget, tile, always-on VPN).</summary>
    public static MobileServices? Resolve() =>
        Instance ?? IPlatformApplication.Current?.Services.GetService(typeof(MobileServices)) as MobileServices;

    /// <summary>For components Android creates itself (the VpnService started by Always-on VPN).</summary>
    public static MobileServices? Instance { get; private set; }

    public global::Android.Content.Context Context { get; }
    public string DataDir { get; }
    public string LogsDir { get; }
    public LogBuffer LogBuffer { get; }
    public ILoggerFactory LoggerFactory { get; }
    public ILogger Logger { get; }
    public JackiDatabase Database { get; }
    public SqliteProfileRepository Profiles { get; }
    public SqliteSubscriptionRepository Subscriptions { get; }
    public SqliteHealthHistoryRepository HealthHistory { get; }
    public SqliteConnectionHistoryRepository ConnectionHistory { get; }
    public Application.Privacy.ClaudeNetworkGuard ClaudeGuard { get; }

    public SettingsStore Settings { get; }
    public CoreBinaryCatalog Catalog { get; }
    public SingBoxCoreEngine SingBox { get; }
    public XrayCoreEngine Xray { get; }
    public NotificationService Notifications { get; }
    public DisconnectTracker Disconnects { get; }
    public InsightStore Insights { get; }
    public ConnectionTuner Tuner { get; }
    public HealthCheckService Health { get; }
    public HttpLiveProbe LiveProbe { get; }
    public SpeedTestService SpeedTest { get; }
    public ConfigParserPipeline Parser { get; }
    public SubscriptionService SubscriptionService { get; }
    public ProfileService ProfileService { get; }
    public RuleSetManager RuleSets { get; }
    public ConnectionOrchestrator Orchestrator { get; }
    public CancellationToken Lifetime => _lifetime.Token;

    private readonly object _initializeGate = new();
    private Task? _initializeTask;
    private Task? _settingsReady;
    public Task InitializeSettingsAsync() {lock(_initializeGate) {return _settingsReady??=Settings.LoadAsync(Lifetime);}}

    /// <summary>Loads settings and history; safe to call more than once.</summary>
    public Task InitializeAsync()
    {
        lock (_initializeGate) { return _initializeTask ??= InitializeCoreAsync(); }
    }

    private async Task InitializeCoreAsync()
    {
        await InitializeSettingsAsync().ConfigureAwait(false);
        await CopySeedRuleSetsAsync().ConfigureAwait(false);
        if (Settings.Current.Routing is { Rules.Count: 0, Preset: Domain.Routing.RoutingPreset.Rule or Domain.Routing.RoutingPreset.IranFriendly } routing)
        {
            var preset = RoutingPresets.Build(routing.Preset);
            Settings.Update(s => s with { Routing = s.Routing with { Rules = preset.Rules, RuleSets = preset.RuleSets, Final = preset.Final } });
        }

        if (RoutingPresets.EnableAdBlockDefault(Settings.Current.Routing.Rules) is { } adsOn)
        {
            Settings.Update(s => s with { Routing = s.Routing with { Rules = adsOn } });
        }

        await Health.LoadAsync(Lifetime).ConfigureAwait(false);
        _network = new AndroidNetworkMonitor(Context, Orchestrator);
        _network.Start();
        _ = Task.Run(Workplace.Refresh);
        Usage.Start();
        SearchDnsIfNeeded();
        _ = Task.Run(async () =>
        {
            try
            {
                await Amnezia.RunAsync(TimeSpan.FromSeconds(10), Lifetime).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        });
        _ = Task.Run(async () =>
        {
            try
            {
                await SubscriptionService.RunAutoUpdateLoopAsync(TimeSpan.FromMinutes(1), Lifetime).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        });
        AccountImport = new Application.Account.AccountSubscriptionImport(Ibox, SubscriptionService, Subscriptions, DataDir, LoggerFactory.CreateLogger("JackiVpn.Account"));
        AccountImport.Attach(Lifetime);
        Ibox.Phone.SampleBattery = () => ((int?)Math.Round(Microsoft.Maui.Devices.Battery.Default.ChargeLevel * 100), Microsoft.Maui.Devices.Battery.Default.State == Microsoft.Maui.Devices.BatteryState.Charging);
        Ibox.AttachControl(Profiles, Orchestrator, "Android", typeof(JackiVpn.Application.Account.IboxServices).Assembly.GetName().Version?.ToString() ?? "unknown",$"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}");
        _ = Task.Run(async () =>
        {
            try
            {
                await SubscriptionService.RunAccountMonitorAsync(Lifetime).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        });
        _ = Task.Run(() => Updates.RunAsync(Lifetime));
    }

    /// <summary>Rule-sets shipped in the APK are copied out once so the first connection never waits for a download.</summary>
    private async Task CopySeedRuleSetsAsync()
    {
        var dir = Path.Combine(DataDir, "rulesets-seed");
        Directory.CreateDirectory(dir);
        foreach (var name in new[] { "geoip-ir.srs", "geosite-category-ir.srs", "geosite-category-ads-all.srs" })
        {
            var target = Path.Combine(dir, name);
            try
            {
                await using var source = await FileSystem.OpenAppPackageFileAsync("rulesets/" + name).ConfigureAwait(false);
                await using var output = File.Create(target);
                await source.CopyToAsync(output).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FileNotFoundException)
            {
                Logger.LogDebug("Shipped rule-set {Name} not copied: {Error}", name, ex.Message);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        Ibox.Dispose();
        await Usage.DisposeAsync().ConfigureAwait(false);
        await Orchestrator.DisposeAsync().ConfigureAwait(false);
        ClaudeGuard.Dispose();
        await _lifetime.CancelAsync().ConfigureAwait(false);
        await Settings.FlushAsync().ConfigureAwait(false);
        _fetcher.Dispose();
        LiveProbe.Dispose();
        LoggerFactory.Dispose();
        _logProvider.Dispose();
        _lifetime.Dispose();
    }
}
