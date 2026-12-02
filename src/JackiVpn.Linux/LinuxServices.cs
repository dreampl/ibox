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
using JackiVpn.Domain.Profiles;
using JackiVpn.Domain.Settings;
using JackiVpn.Infrastructure.Logging;
using JackiVpn.Infrastructure.Persistence;
using JackiVpn.Routing;
using JackiVpn.Subscriptions.Fetching;
using JackiVpn.Subscriptions.Parsing;
using Microsoft.Extensions.Logging;

namespace JackiVpn.Linux;

/// <summary>Composition root shared by the command line and the desktop window (same core as Windows/Android).</summary>
public sealed class LinuxServices : IAsyncDisposable
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly string _singBoxPath;

    public LinuxServices(INotificationSink sink, Func<bool> setDesktopProxy)
    {
        // Under sudo, keep using the invoking user's data (handed back to them in DisposeAsync).
        var sudoUser = Environment.GetEnvironmentVariable("SUDO_USER");
        RunningUnderSudo = sudoUser is { Length: > 0 } && Environment.UserName == "root";
        var home = RunningUnderSudo ? Path.Combine("/home", sudoUser!) : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        DataDir = Path.Combine(home, ".local", "share", "jackivpn");
        // Test copies keep their data apart from the real one.
        if (Environment.GetEnvironmentVariable("JACKIVPN_DATA_ROOT") is { Length: > 0 } root)
        {
            DataDir = Path.GetFullPath(root);
        }
        foreach (var dir in new[] { DataDir, LogsDir, Path.Combine(DataDir, "state"), Path.Combine(DataDir, "rulesets"), Path.Combine(DataDir, "run") })
        {
            Directory.CreateDirectory(dir);
        }

        LogBuffer = new LogBuffer(3000);
        var logProvider = new RedactingFileLoggerProvider(new LoggingOptions { Directory = LogsDir, FilePrefix = "linux" }, LogBuffer);
        _loggerFactory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Debug).AddProvider(logProvider));
        Logger = _loggerFactory.CreateLogger("JackiVpn.Linux");

        var database = new JackiDatabase(Path.Combine(DataDir, "jackivpn.db"));
        var protector = new KeyFileSecretProtector(Path.Combine(DataDir, "secret.key"));
        Profiles = new SqliteProfileRepository(database, protector);
        Ibox = new Application.Account.IboxServices(DataDir, protector, _loggerFactory.CreateLogger("JackiVpn.Account"));
        Subscriptions = new SqliteSubscriptionRepository(database, protector);
        var healthHistory = new SqliteHealthHistoryRepository(database);
        Settings = new SettingsStore(new SqliteSettingsRepository(database), _loggerFactory.CreateLogger("JackiVpn.Settings"));
        var updatesLog = _loggerFactory.CreateLogger("IBOX.Updates");
        Updates = new(new Infrastructure.Updates.AppUpdateService(updatesLog), () => Settings.Current.Updates, typeof(LinuxServices).Assembly.GetName().Version ?? new Version(0,0,0), LinuxUpdateSession.Platform(AppContext.BaseDirectory,File.Exists("/var/lib/dpkg/info/jackivpn.list")), null, updatesLog);
        Func<AppSettings> settings = () => Settings.Current;
        Accounts = new Application.Accounts.LocalAccountService(Path.Combine(DataDir, "profiles"), protector, Settings, _loggerFactory.CreateLogger("JackiVpn.Profiles"));
        DualVpn = new Application.Workplace.SecondVpnService(Settings, Profiles, protector, OperatingSystem.IsLinux() ? new LinuxIpsec() : null, _loggerFactory.CreateLogger("JackiVpn.DualVpn"));

        var coresDir = Path.Combine(AppContext.BaseDirectory, "cores");
        var catalog = new CoreBinaryCatalog(coresDir, Path.Combine(coresDir, "manifest.json"));
        var singBox = new SingBoxCoreEngine(catalog, _loggerFactory.CreateLogger<SingBoxCoreEngine>());
        _singBoxPath = catalog.PathOf(Domain.Connection.CoreKind.SingBox);
        var xray = new XrayCoreEngine(catalog, _loggerFactory.CreateLogger<XrayCoreEngine>());
        var workDir = Path.Combine(DataDir, "run");
        var notifications = new NotificationService(sink, () => Settings.Current.Notifications, _loggerFactory.CreateLogger("JackiVpn.Notifications"));
        var disconnects = new DisconnectTracker();
        var insights = Insights = new InsightStore(Path.Combine(DataDir, "state", "insights.json"));
        GnomeProxy.MarkerPath = Path.Combine(DataDir, "state", "desktop-proxy.mode");
        Workplace = new Application.Workplace.WorkplaceService(new LinuxNetworkFacts(), settings, _loggerFactory.CreateLogger("JackiVpn.Workplace"));
        Func<string> networkKey = () => Workplace.Facts.Key is { Length: > 0 } key ? key : "default";
        var tuner = new ConnectionTuner(catalog, singBox, xray, healthHistory, insights, settings, workDir, _loggerFactory.CreateLogger("JackiVpn.Tuning")) { NetworkKey = networkKey };
        Health = new HealthCheckService(catalog, singBox, xray, healthHistory, settings, disconnects.Recent, workDir, _loggerFactory.CreateLogger("JackiVpn.Health"))
        {
            PrepareProfile = tuner.PrepareForProbe,
        };
        var fetcher = new SafeHttpFetcher();
        var parser = new ConfigParserPipeline();
        SubscriptionService = new SubscriptionService(Subscriptions, Profiles, () => fetcher, parser, settings, _loggerFactory.CreateLogger("JackiVpn.Subscriptions"), notifications);
        ProfileService = new ProfileService(Profiles, parser);
        AccountTransfer = new Application.Accounts.AccountTransfer(Settings, Profiles, Subscriptions, SubscriptionService, DualVpn, Accounts, "Linux", _loggerFactory.CreateLogger("JackiVpn.Accounts"));

        var ruleSets = new RuleSetManager(Path.Combine(DataDir, "rulesets"), new RuleSetDownloader(() => fetcher), _loggerFactory.CreateLogger("JackiVpn.RuleSets"))
        {
            SeedDirectory = Path.Combine(AppContext.BaseDirectory, "rulesets-seed"),
        };
        var plans = new SessionPlanFactory(catalog);
        var sessionLogger = _loggerFactory.CreateLogger("JackiVpn.Session");
        Rescue = new Application.Connectivity.EndpointRescue(tuner, insights, settings, networkKey, _loggerFactory.CreateLogger("JackiVpn.Rescue"))
        {
            // In TUN mode while connected the app's own sockets use the tunnel: probing then would measure the tunnel.
            CanProbeDirectly = () => Orchestrator!.State != Domain.Connection.ConnectionState.Connected || Settings.Current.Connection.Mode != Domain.Connection.ConnectionMode.Tun,
        };
        DnsFinder = new Application.Connectivity.DnsFinder(Path.Combine(DataDir, "state", "dns-choice.json"), networkKey, _loggerFactory.CreateLogger("JackiVpn.Dns"))
        {
            Extra = () => Settings.Current.Dns.Custom.Select(Application.Connectivity.DnsCandidate.From),
        };
        AdapterDns = new Application.Connectivity.AdapterDnsService(new LinuxAdapterDns(), Path.Combine(DataDir, "state", "adapter-dns-original.json"), _loggerFactory.CreateLogger("JackiVpn.AdapterDns"));
        Orchestrator = new ConnectionOrchestrator(new OrchestratorDependencies
        {
            NetworkKey = networkKey,
            BestDns = () => DnsFinder.BestForNetwork(),
            Traffic = () => Traffic?.CurrentPolicy(),
            DualOnlyTraffic = () => Traffic?.CurrentPolicy(dualOnly: true),
            AuthorizeProfile = SubscriptionService.AuthorizeConnectionAsync,
            BeforeBackendStop = ct=>ClaudeGuard?.BlockBeforeStopAsync(ct)??Task.CompletedTask,
            BeforeMainConnect = ct => DualVpn.PrepareMainAsync(ct),
            Limits = () => Traffic?.CurrentLimits() ?? Domain.Usage.TrafficLimits.None,
            Rescue = Rescue,
            Settings = settings,
            Profiles = Profiles,
            Subscriptions = Subscriptions,
            History = new SqliteConnectionHistoryRepository(database),
            Health = Health,
            RuleSets = ruleSets,
            Tuner = tuner,
            Insights = insights,
            Notifications = notifications,
            LiveProbe = new HttpLiveProbe(),
            Disconnects = disconnects,
            Logger = _loggerFactory.CreateLogger("JackiVpn.Connection"),
            BackendFactory = mode => new LinuxBackend(plans, singBox, xray,
                () => new SupervisorRunner(new CoreSupervisor(catalog, singBox, xray, workDir, sessionLogger)),
                mode, setDesktopProxy(), sessionLogger),
        });
        fetcher.IsTunnelAddress = Application.Connectivity.TunnelAddresses.FakeIp(settings, Orchestrator);

        UsageBook = new Application.Usage.UsageBook(Path.Combine(DataDir, "state", "usage.json"));
        Usage = new Application.Usage.UsageMonitor(UsageBook, new Application.Usage.DotNetNicCounters(), Orchestrator.GetConnectionsAsync, settings, notifications, _loggerFactory.CreateLogger("JackiVpn.Usage"))
        {
            WorkplaceDailyCapMb = () => Workplace.Active?.Rules.DailyCapMb ?? 0,
            InternalDomains = () => Workplace.Active?.InternalDomains ?? [],
        };
        Traffic = new Application.Traffic.TrafficController(Orchestrator, settings, Workplace, Usage, _loggerFactory.CreateLogger("JackiVpn.Traffic"));
        // A changed second VPN (names, subnets, its route) lives in the core configuration: reconnect to apply it.
        DualVpn.Changed += (_, _) => _ = Traffic.SettingsChangedAsync();
        Traffic.DetectDual = DualVpn.Detect;
        DualVpn.Attach(Orchestrator);
        RoutingWatcher = new Application.Routing.RoutingWatcher(Settings, Orchestrator, _loggerFactory.CreateLogger("JackiVpn.Routing"));
        // Opt-in automations (Settings › Automations): started and stopped to follow the settings.
        Automations = new Application.Automations.AutomationManager(new Application.Automations.AppAutomationEnvironment(
            Settings, Orchestrator, Health, SubscriptionService, Profiles, Subscriptions,
            (c, t, m) => notifications.Notify(c, t, m),null));
        Automations.Apply(Settings.Current.Automations);
        Settings.Changed += (_, s) => Automations.Apply(s.Automations);
        RoutingEditor = new Application.Routing.RoutingEditorServer(Settings, _loggerFactory.CreateLogger("JackiVpn.RoutingEditor"));
        Agent = new Application.Agent.AgentPipeServer(
            new Application.Agent.AgentController(new Application.Agent.AgentDependencies
            {
                Settings = Settings,
                Orchestrator = Orchestrator,
                Profiles = Profiles,
                Health = Health.Snapshot,
                CountryOf = fp => Insights.Get(fp)?.Exit?.CountryCode,
                DnsFinder = DnsFinder,
                SpeedTest = SpeedTest,
                Subscriptions = Subscriptions,
                SubscriptionService = SubscriptionService,
                ProfileService = ProfileService,
                SetDualVpn = (on, token) => DualVpn.SetEnabledAsync(on, token),
                SetTraffic = mode =>
                {
                    if (!Enum.TryParse<Domain.Usage.TrafficMode>(mode, true, out var selected) || !Enum.IsDefined(selected)) { return "Unknown traffic mode."; }
                    Settings.Update(x => x with { Traffic = x.Traffic with { Mode = selected } });
                    return null;
                },
                Eco = () =>
                {
                    var today = UsageBook.DayTotals(DateOnly.FromDateTime(DateTime.Now));
                    var dual = Settings.Current.DualVpn;
                    var facts = Workplace.Facts;
                    return new Domain.Agent.AgentEco
                    {
                        Status = new() { State = string.Empty },
                        TrafficMode = Traffic.Mode.ToString().ToLowerInvariant(),
                        UsedTodayBytes = today.Length > 1 ? today[0] + today[1] : 0,
                        DualVpnName = dual.IsConfigured ? dual.Name : null,
                        DualVpnOn = dual.Enabled && dual.IsConfigured,
                        DualVpnText = dual.IsConfigured ? DualVpn.Describe(Orchestrator.Status.State) : null,
                        Network = facts.Ssid ?? facts.AdDomain ?? facts.DnsSuffix,
                    };
                },
                Logger = _loggerFactory.CreateLogger("JackiVpn.Agent"),
            }),
            () => Settings.Current.Agent,
            _loggerFactory.CreateLogger("JackiVpn.Agent"));
        RuleSets = ruleSets;

        var privacyLog = _loggerFactory.CreateLogger("JackiVpn.Privacy");
        Privacy = new Application.Privacy.PrivacyFeatures(
            Orchestrator,
            new Application.Privacy.TimeZoneSync(new LinuxTimeZoneControl(Path.Combine(DataDir, "state", "timezone-original.txt")), () => Settings.Current, privacyLog),
            new Application.Privacy.OurServerDetector(
                ct => Application.Privacy.OurServerDetector.LookupPublicIpAsync(Settings.Current.Probe, ct),
                async ct => Application.Privacy.OurServerDetector.KnownIps(Insights, await Profiles.GetAllAsync(ct).ConfigureAwait(false)),
                Application.Privacy.OurServerDetector.ForeignTunnelUp,
                () => Settings.Current,
                privacyLog));
        Settings.Changed += (_, _) => Privacy.OnSettingsChanged();
        ClaudeGuard=new Application.Privacy.ClaudeNetworkGuard(Settings,()=>Orchestrator.State,new LinuxClaudeGuard());ClaudeGuard.Start();
        Orchestrator.StatusChanged+=(_,status)=>ClaudeGuard.Observe(status.State);
        UpdateSession = new(Updates,DataDir,()=>Orchestrator.DisconnectAsync(),LinuxUpdateSession.InstallDebAsync);
    }

    /// <summary>Time zone matching and the "already on our servers through another app / the router" check.</summary>
    public Application.Privacy.PrivacyFeatures Privacy { get; }

    public Application.Privacy.ClaudeNetworkGuard ClaudeGuard { get; }

    public Application.Workplace.WorkplaceService Workplace { get; }

    /// <summary>The standalone second VPN (Dual VPN).</summary>
    public Application.Workplace.SecondVpnService DualVpn { get; }

    /// <summary>Account export/import (.ibox) between Windows, Linux and Android.</summary>
    public Application.Accounts.AccountTransfer AccountTransfer { get; }

    public Application.Connectivity.EndpointRescue Rescue { get; }

    public Application.Usage.UsageBook UsageBook { get; }

    public Application.Usage.UsageMonitor Usage { get; }

    public Application.Traffic.TrafficController Traffic { get; }

    /// <summary>Finds the fastest clean resolver of each network (smart DNS).</summary>
    public Application.Connectivity.DnsFinder DnsFinder { get; }

    /// <summary>DNS servers of the network adapters (NetworkManager).</summary>
    public Application.Connectivity.AdapterDnsService AdapterDns { get; }

    /// <summary>Applies routing changes to the running connection.</summary>
    public Application.Routing.RoutingWatcher RoutingWatcher { get; }

    public Application.Automations.AutomationManager Automations { get; }

    /// <summary>The node-based routing editor in the browser (loopback, on demand).</summary>
    public Application.Routing.RoutingEditorServer RoutingEditor { get; }

    /// <summary>Control by the command line and AI agents (MCP), when the user turns it on (desktop window only).</summary>
    public Application.Agent.AgentPipeServer Agent { get; }

    public RuleSetManager RuleSets { get; }

    public string DataDir { get; }

    public string LogsDir => Path.Combine(DataDir, "logs");

    public bool RunningUnderSudo { get; }

    public ILogger Logger { get; }

    public LogBuffer LogBuffer { get; }

    public SpeedTestService SpeedTest { get; } = new();

    /// <summary>What the desktop's media players are playing (MPRIS), for the notch.</summary>
    public Application.Media.INowPlayingSource NowPlaying { get; } = new MprisNowPlaying();

    /// <summary>IBOX account (Telegram): subscription management and music (its player is also an INowPlayingSource).</summary>
    public Application.Account.IboxServices Ibox { get; }

    /// <summary>Adds the Telegram account's subscriptions after sign-in.</summary>
    public Application.Account.AccountSubscriptionImport AccountImport { get; private set; } = null!;

    /// <summary>What IBOX learned per server (last exit country, working fixes).</summary>
    public InsightStore Insights { get; }

    public SqliteProfileRepository Profiles { get; }

    public SqliteSubscriptionRepository Subscriptions { get; }

    public SettingsStore Settings { get; }

    /// <summary>Local profiles: each person's own (encrypted) settings.</summary>
    public Application.Accounts.LocalAccountService Accounts { get; }

    public HealthCheckService Health { get; }

    public SubscriptionService SubscriptionService { get; }

    public ProfileService ProfileService { get; }

    public ConnectionOrchestrator Orchestrator { get; }

    public LinuxUpdateSession UpdateSession { get; private set; } = null!;
    public Infrastructure.Updates.UpdateMonitor Updates { get; private set; } = null!;

    public async Task InitializeAsync(CancellationToken ct)
    {
        await Settings.LoadAsync(ct).ConfigureAwait(false);
        await Accounts.InitializeAsync(ct).ConfigureAwait(false);
        if (Settings.Current.Routing is { Rules.Count: 0, Preset: Domain.Routing.RoutingPreset.Rule or Domain.Routing.RoutingPreset.IranFriendly } routing)
        {
            var preset = RoutingPresets.Build(routing.Preset);
            Settings.Update(s => s with { Routing = s.Routing with { Rules = preset.Rules, RuleSets = preset.RuleSets, Final = preset.Final } });
        }

        if (RoutingPresets.EnableAdBlockDefault(Settings.Current.Routing.Rules) is { } adsOn)
        {
            Settings.Update(s => s with { Routing = s.Routing with { Rules = adsOn } });
        }

        await Health.LoadAsync(ct).ConfigureAwait(false);
        AccountImport = new Application.Account.AccountSubscriptionImport(Ibox, SubscriptionService, Subscriptions, DataDir, _loggerFactory.CreateLogger("JackiVpn.Account"));
        AccountImport.Attach(CancellationToken.None);
        Ibox.AttachControl(Profiles, Orchestrator, "Linux", typeof(JackiVpn.Application.Account.IboxServices).Assembly.GetName().Version?.ToString() ?? "unknown");
        GnomeProxy.RecoverStale(Logger);
        _ = Task.Run(Workplace.Refresh, CancellationToken.None);
        System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += (_, _) => _ = Task.Run(Workplace.Refresh, CancellationToken.None);
        Usage.Start();
    }

    /// <summary>Background DNS search for a network without a fresh result (desktop window only, never through the tunnel).</summary>
    public void SearchDnsIfNeeded()
    {
        if (DnsFinder.NeedsSearch() && Rescue.CanProbeDirectly())
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(4)).ConfigureAwait(false);
                    await DnsFinder.SearchAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Logger.LogDebug("Background DNS search ended: {Error}", ex.Message);
                }
            });
        }
    }

    /// <summary>Before a whole-system (TUN) connect: the one-time setup so connecting does not ask for the password.</summary>
    public async Task PrepareTunAsync(CancellationToken ct)
    {
        if (Settings.Current.Connection.Mode != Domain.Connection.ConnectionMode.Tun)
        {
            return;
        }

        // One password for the session (the helper); if that is declined or impossible, the earlier one-time setup.
        if (!await LinuxPrivilege.EnsureAsync(Logger, ct).ConfigureAwait(false))
        {
            await LinuxTunAccess.EnsureAsync(_singBoxPath, Logger, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Servers ordered by subscription (manual imports last), as the list shows them.</summary>
    public async Task<IReadOnlyList<ProxyProfile>> ServersAsync(CancellationToken ct) =>
        (await Profiles.GetAllAsync(ct).ConfigureAwait(false))
            .Where(p => p.Origin.ProviderId != Application.Workplace.SecondVpnService.OwnedTag) // the Dual VPN's config has its own card
            .OrderBy(p => p.Origin.SubscriptionId ?? "~", StringComparer.Ordinal).ToList();

    public async Task<Dictionary<string, string>> SubscriptionNamesAsync(CancellationToken ct) =>
        (await Subscriptions.GetAllAsync(ct).ConfigureAwait(false)).ToDictionary(s => s.Id, s => s.Name, StringComparer.Ordinal);

    public async ValueTask DisposeAsync()
    {
        LinuxPrivilege.Stop();
        await Accounts.SaveActiveAsync(CancellationToken.None).ConfigureAwait(false);
        await Agent.DisposeAsync().ConfigureAwait(false);
        Ibox.Dispose();
        UpdateSession?.Pause();
        Updates?.Service.Dispose();
        await RoutingEditor.DisposeAsync().ConfigureAwait(false);
        await Usage.DisposeAsync().ConfigureAwait(false);
        await Orchestrator.DisposeAsync().ConfigureAwait(false);
        ClaudeGuard.Dispose();
        _loggerFactory.Dispose();
        if (RunningUnderSudo && Environment.GetEnvironmentVariable("SUDO_UID") is { } uid && Environment.GetEnvironmentVariable("SUDO_GID") is { } gid)
        {
            using var chown = System.Diagnostics.Process.Start("chown", ["-R", $"{uid}:{gid}", DataDir]);
            chown?.WaitForExit(10000);
        }
    }
}
