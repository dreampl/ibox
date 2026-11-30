using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using JackiVpn.Application.Connection;
using JackiVpn.Desktop.Composition;
using JackiVpn.Desktop.Services;
using JackiVpn.Desktop.ViewModels;
using JackiVpn.Desktop.Views;
using JackiVpn.Domain.Settings;
using JackiVpn.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace JackiVpn.Desktop;

public partial class App : System.Windows.Application
{
    // One instance per data folder: a copy pointed at another folder (JACKIVPN_DATA_ROOT, used for testing) is
    // separate and never activates or blocks the installed app.
    private static readonly string InstanceSuffix = Environment.GetEnvironmentVariable("JACKIVPN_DATA_ROOT") is { Length: > 0 } root
        ? "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(root.ToUpperInvariant())))[..12]
        : string.Empty;

    private static readonly string MutexName = @"Local\JackiVpn.Desktop.SingleInstance" + InstanceSuffix;
    private static readonly string ActivateEventName = @"Local\JackiVpn.Desktop.Activate" + InstanceSuffix;

    private Mutex? _singleInstance;
    private EventWaitHandle? _activate;
    private AppServices? _services;
    private TrayService? _tray;
    private MainWindow? _window;
    private MiniWindow? _mini;
    private bool _switching;
    private MainViewModel? _vm;
    private ActivityDetector? _activity;
    internal BluetoothPhoneSource PhoneBluetooth { get; } = new();
    private GameLaunchSource? _gameArrivals;
    private readonly Domain.Bar.PhoneInbox _phoneInbox = new();
    private int _exiting;
    private StartupSplash? _splash;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ArgumentNullException.ThrowIfNull(e);

        // Emergency network restore: its own short-lived process, so it works even if the main window hangs.
        if (e.Args.Contains(EmergencyRestore.Argument, StringComparer.OrdinalIgnoreCase))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var lines = await EmergencyRestore.RunAsync();
            MessageBox.Show("Emergency network restore finished:\n\n• " + string.Join("\n• ", lines) + "\n\nOpen IBOX again to reconnect.",
                "IBOX", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Single instance: a second launch just brings the running window to the front.
        _singleInstance = new Mutex(initiallyOwned: true, MutexName, out var created);
        if (!created)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ActivateEventName);
                existing.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }

            Shutdown();
            return;
        }

        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        new Thread(() =>
        {
            while (_activate.WaitOne())
            {
                if (Volatile.Read(ref _exiting) != 0)
                {
                    return;
                }

                Dispatcher.BeginInvoke(ShowWindow);
            }
        })
        { IsBackground = true, Name = "Activation listener" }.Start();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnFatalException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _services?.Logger.LogWarning("Unobserved task exception: {Error}", SecretRedactor.Redact(args.Exception.GetBaseException().Message));
            args.SetObserved();
        };

        ThemeManager.Apply(AppTheme.System);
        Motion.Reduced = !SystemParameters.ClientAreaAnimation;
        if (!e.Args.Contains(StartupManager.MinimizedArgument, StringComparer.OrdinalIgnoreCase))
        {
            _splash = new StartupSplash();
            _splash.Show();
            await Dispatcher.Yield(DispatcherPriority.Background);
        }
        if (InstanceSuffix.Length == 0)
        {
            StartupManager.Refresh();
        }

        try
        {
            await StartAsync(e.Args.Contains(StartupManager.MinimizedArgument, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _splash?.Close();
            _splash = null;
            _services?.Logger.LogCritical("Startup failed: {Error}", SecretRedactor.Redact(ex.ToString()));
            MessageBox.Show("IBOX could not start:\n\n" + SecretRedactor.Redact(ex.Message), "IBOX", MessageBoxButton.OK, MessageBoxImage.Error);
            await ExitAsync();
        }
    }

    private async Task StartAsync(bool launchedMinimized)
    {
        _tray = new TrayService(() => CurrentWindow is { IsVisible: true, IsActive: true } w && w.WindowState != WindowState.Minimized);
        _services = new AppServices(_tray);
        await _services.Settings.LoadAsync(CancellationToken.None);
        await _services.Accounts.InitializeAsync(CancellationToken.None);
        _services.Agent.Sync();

        // A waiting IBAR connects as soon as IBOX is up (it waits on this event; nobody polls).
        try
        {
            using var ready = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, Services.Ecosystem.ReadyEvent);
            ready.Set();
        }
        catch (Exception ex) when (ex is System.Threading.WaitHandleCannotBeOpenedException or UnauthorizedAccessException or System.IO.IOException)
        {
            // IBAR will find IBOX on its next start
        }

        // First run (or settings from before presets were materialized): write the selected preset's rules
        // into the editable rule list. A user who removed every rule has Preset = Custom and is left alone.
        if (_services.Settings.Current.Routing is { Rules.Count: 0, Preset: Domain.Routing.RoutingPreset.Rule or Domain.Routing.RoutingPreset.IranFriendly } routing)
        {
            var preset = Routing.RoutingPresets.Build(routing.Preset);
            _services.Settings.Update(s => s with { Routing = s.Routing with { Rules = preset.Rules, RuleSets = preset.RuleSets, Final = preset.Final } });
        }

        // Ads blocked by default since 2.2: switches on the old, never-touched "off" rule once (see EnableAdBlockDefault).
        if (Routing.RoutingPresets.EnableAdBlockDefault(_services.Settings.Current.Routing.Rules) is { } adsOn)
        {
            _services.Settings.Update(s => s with { Routing = s.Routing with { Rules = adsOn } });
        }

        var settings = _services.Settings.Current;
        Motion.Reduced = settings.Ui.ReduceMotion || !SystemParameters.ClientAreaAnimation;
        ThemeManager.Apply(settings.Ui.Theme);
        _services.ApplyLogLevel(settings.Logging.MinimumLevel);
        var version = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
        _services.Logger.LogInformation("{Product} {Version} starting (OS {Os}).", Domain.ProductInfo.DisplayName, version, Environment.OSVersion.VersionString);

        // Undo anything a previous, uncleanly terminated session left behind (system proxy, orphaned cores).
        var recovered = false;
        try
        {
            var report = await _services.UserRecovery.RecoverAsync(_services.Lifetime);
            recovered = report.WasDirty;
            foreach (var a in report.Actions)
            {
                _services.Logger.Log(a.Success ? LogLevel.Information : LogLevel.Error, "Startup recovery: {Step}: {Detail}", a.Step, a.Detail);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _services.Logger.LogError("Startup recovery failed: {Error}", SecretRedactor.Redact(ex.Message));
        }

        // A time zone left by a crashed session goes back before anything reconnects; then one "already on our
        // servers through another app?" check (repeated only when the network changes).
        _ = _services.Privacy.StartAsync(_services.Lifetime);

        WheelScrolling.Install();
#if DEBUG
        PerfProbe.StartIfAsked(_services.Logger);
#endif
        _vm = new MainViewModel(_services, new DialogService());
        if (settings.Ui.MiniView)
        {
            _mini = CreateMiniWindow();
        }
        else
        {
            _window = CreateMainWindow();
        }

        MainWindow = CurrentWindow;
        _vm.ViewModeRequested += (_, mini) => _ = SwitchViewAsync(mini);
        _vm.PropertyChanged += (_, e) =>
        {
            // Something navigated to a page (notch "Customize", the TUN service hint, the tour): that needs the full window.
            if (e.PropertyName == nameof(MainViewModel.Selected) && _mini is not null && !_switching)
            {
                _ = SwitchViewAsync(false);
            }
        };
        ThemeManager.Changed += (_, _) => _vm?.RefreshTheme();
        _services.Orchestrator.StatusChanged += (_, _) => Dispatcher.BeginInvoke(UpdateEfficiencyMode);
        OnMainWindowOnScreen(false); // until the window is shown (it may start in the tray)

        _tray.OpenRequested += (_, _) => ShowWindow();
        _tray.ToggleRequested += (_, _) => _vm.Dashboard.ToggleCommand.Execute(null);
        _tray.ExitRequested += (_, _) => _ = ExitAsync();
        _services.Orchestrator.StatusChanged += (_, s) => Dispatcher.BeginInvoke(() => _tray.Update(s));
        _services.Settings.Changed += (_, s) => Dispatcher.BeginInvoke(() =>
        {
            Motion.Reduced = s.Ui.ReduceMotion || !SystemParameters.ClientAreaAnimation;
            if (s.Ui.Theme != ThemeManager.Current)
            {
                ThemeManager.Apply(s.Ui.Theme);
            }
        });
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SessionEnding += OnSessionEnding;

        if (_splash is { } splash)
        {
            await splash.FinishAsync();
            _splash = null;
        }
        if (!(launchedMinimized || settings.Startup.StartMinimized))
        {
            CurrentWindow!.Show();
        }

        await _vm.InitializeAsync();
        _services.StartBackground();
        var tour = Application.Onboarding.Tour.ShouldShow(_services.Settings.Current.Ui.TourSeen, (await _services.Profiles.GetAllAsync(_services.Lifetime)).Count);
        if (_window is { IsVisible: true } && (tour || _services.Ibox.ShouldOfferSignIn))
        {
            // A fresh install: the short tour, then the optional Telegram sign-in, once the window has settled
            // (not blocking the rest of the start).
            _ = Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(600);
                await _vm.ShowTourAsync();
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        SetupNotch();
        PhoneBluetooth.Notice += async notice => { var alert=await PhoneAlertIcon.FromBluetoothAsync(notice,PhoneBluetooth.DeviceName); _ = Dispatcher.BeginInvoke(() => { if (_services.Ibox.Tokens.Get("phone-bt") == "yes") { _notch?.ShowAlert(alert); } }); };
        PhoneBluetooth.Battery += level => Dispatcher.BeginInvoke(() => _notch?.SetBluetoothPhoneBattery(level));
        if (_services.Ibox.Tokens.Get("phone-bt") == "yes" && _services.Ibox.Tokens.Get("phone-bt-id") is { Length: > 0 } phoneId) { _ = ReconnectPhoneAsync(phoneId); }
        _gameArrivals = new GameLaunchSource(name => _notch?.ShowGameStarted(name));
        _activity = new ActivityDetector(_services.Orchestrator, _services.LoggerFactory.CreateLogger("JackiVpn.Activity")) { GameChanged = _services.Traffic.ReportGame };
        _activity.Start();
        if (recovered)
        {
            _vm.ShowToast("Network restored", "Settings changed by an earlier session that did not exit cleanly were restored.", warning: true);
        }

        if (await TryAdoptServiceTunnelAsync())
        {
            _vm.ShowToast("Still connected", "The VPN kept running while the app was closed; it is shown and monitored again.");
            return;
        }

        if (settings.Startup.AutoConnect)
        {
            if (settings.Connection.Mode != Domain.Connection.ConnectionMode.Tun || await _services.Service.RefreshAsync(_services.Lifetime) == ServiceAvailability.Running)
            {
                await _services.Orchestrator.ConnectAsync(new ConnectRequest(), _services.Lifetime);
            }
        }
    }

    private bool _efficiencyMode;
    private CancellationTokenSource? _hiddenCts;

    /// <summary>
    /// The window left or came back to the screen: live polling (ping, usage, clocks) slows down or stops, optional
    /// work waits, and after a while hidden the memory the UI no longer needs is given back.
    /// </summary>
    private void OnMainWindowOnScreen(bool shown)
    {
        if (_services is null)
        {
            return;
        }

        _services.Background.Hidden = !shown;
        _services.Orchestrator.SetBackground(!shown);
        _vm?.SetOnScreen(shown);
        UpdateEfficiencyMode();
        _hiddenCts?.Cancel();
        _hiddenCts = null;
        if (!shown)
        {
            var cts = _hiddenCts = new CancellationTokenSource();
            _ = Task.Delay(TimeSpan.FromSeconds(15), cts.Token).ContinueWith(
                _ =>
                {
                    // One full compacting collection: pages, images and caches of the hidden UI go back to Windows.
                    System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                },
                cts.Token,
                TaskContinuationOptions.OnlyOnRanToCompletion,
                TaskScheduler.Default);
        }
    }

    /// <summary>
    /// Windows efficiency mode for this process while it is hidden — except while the in-app traffic relay carries
    /// the user's traffic (System Proxy mode), which must never be slowed.
    /// </summary>
    private void UpdateEfficiencyMode()
    {
        if (_services is null)
        {
            return;
        }

        var status = _services.Orchestrator.Status;
        var relayInApp = !Domain.Connection.ConnectionStateRules.IsIdle(status.State) && _services.Settings.Current.Connection.Mode == Domain.Connection.ConnectionMode.SystemProxy;
        var on = _services.Background.Hidden && !relayInApp;
        if (on != _efficiencyMode)
        {
            _efficiencyMode = on;
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            JackiVpn.Cores.Hosting.ProcessTuning.SetEfficiencyMode(self, on, _services.Logger);
            _services.Logger.LogDebug("Efficiency mode {State}.", on ? "on" : "off");
        }
    }

    private Views.NotchWindow? _notch;
    private Services.MediaSessionSource? _media;
    private Services.NotchShelf? _shelf;
    private Services.AiAssistants? _assistants;

    /// <summary>The notch follows its setting (Settings page or tray menu) and mirrors the connection.</summary>
    private async Task ReconnectPhoneAsync(string id)
    {
        try { await PhoneBluetooth.ConnectAsync(id); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { _vm?.ShowToast("Phone not connected", "Open Devices & Nex Family → iPhone Bluetooth to reconnect."); }
    }
    private void SetupNotch()
    {
        if (_services is null || _tray is null || _vm is null)
        {
            return;
        }

        var services = _services;

        // The notch's shelf and the AI assistants (Claude / ChatGPT notifications, Claude Code / Codex requests).
        _shelf = new Services.NotchShelf(System.IO.Path.Combine(services.Paths.UserDataRoot, "shelf"));
        _assistants = new Services.AiAssistants(services.LoggerFactory.CreateLogger("JackiVpn.Notch"), InstanceSuffix);
        _assistants.Alert += (_, alert) => Dispatcher.BeginInvoke(() => _notch?.ShowAlert(alert));
        _assistants.Activity += (_, a) => Dispatcher.BeginInvoke(() => _notch?.SetAgentActivity(a.Source, a.Activity, a.Icon));
        _assistants.Ask = (message, icon, ct) =>
            Dispatcher.InvokeAsync(() => _notch?.AskAsync(message, icon, ct) ?? Task.FromResult(Domain.Agent.NotchBridge.AskThere)).Task.Unwrap();

        void Sync(Domain.Settings.NotchSettings n)
        {
            _tray!.SetNotchChecked(n.Enabled);
            // IBAR (the notch app) running: it shows the notch and serves the assistants; IBOX steps aside.
            var show = n.Enabled && !services.Agent.NotchYielded && !Services.Ecosystem.IbarRunning();
            _assistants.Sync(show && n.AiAssistants);
            if (show && _notch is null)
            {
                _notch = new Views.NotchWindow();
                _notch.OpenRequested += (_, _) => ShowWindow();
                _notch.ToggleRequested += (_, _) => _vm!.Dashboard.ToggleCommand.Execute(null);
                _notch.CustomizeRequested += (_, _) =>
                {
                    ShowWindow();
                    _vm!.Navigate(_vm.Settings);
                };
                _notch.HideRequested += (_, _) => SetNotch(false);
                _notch.Moved += (_, x) => services.Settings.Update(s => s with { Ui = s.Ui with { Notch = s.Ui.Notch with { Position = x } } });
                if (_media is null)
                {
                    // Now playing: read from Windows' media session only while the notch is on.
                    _media = new Services.MediaSessionSource();
                    _media.Changed += (_, item) => Dispatcher.BeginInvoke(() => _notch?.SetNowPlaying(item));
                    _media.Start();
                }

                _notch.MediaCommand += (_, c) => _ = c switch
                {
                    < 0 => _media!.PreviousAsync(),
                    > 0 => _media!.NextAsync(),
                    _ => _media!.PlayPauseAsync(),
                };
                _notch.SeekRequested += (_, t) => _ = _media!.SeekAsync(t);
                _notch.SetNowPlaying(_media.Current);
                _notch.AttachShelf(_shelf);
                _notch.Apply(n);
                _notch.Update(services.Orchestrator.Status, Domain.Visuals.ModePalette.Of(services.Orchestrator.Status.Activity, services.Traffic.Mode));
                _notch.Show();
            }
            else if (!show && _notch is not null)
            {
                _notch.Close();
                _notch = null;
            }
            else
            {
                _notch?.Apply(n);
            }
        }

        void SetNotch(bool on) => services.Settings.Update(s => s with { Ui = s.Ui with { Notch = s.Ui.Notch with { Enabled = on } } });
        void Mirror() => _notch?.Update(services.Orchestrator.Status, Domain.Visuals.ModePalette.Of(services.Orchestrator.Status.Activity, services.Traffic.Mode));

        _tray.NotchToggled += (_, on) => SetNotch(on);
        services.Settings.Changed += (_, s) => Dispatcher.BeginInvoke(() => Sync(s.Ui.Notch));
        services.Settings.Changed += (_, _) => Dispatcher.BeginInvoke(Mirror);
        services.Orchestrator.StatusChanged += (_, _) => Dispatcher.BeginInvoke(Mirror);
        services.Traffic.Changed += (_, _) => Dispatcher.BeginInvoke(Mirror);
        services.Agent.NotchYieldChanged += (_, _) => Dispatcher.BeginInvoke(() => Sync(services.Settings.Current.Ui.Notch));
        Sync(services.Settings.Current.Ui.Notch);
        services.Ibox.Phone.Changed += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _notch?.SetPhoneBatteries(services.Ibox.Phone.Current);
            foreach (var alert in _phoneInbox.Update(services.Ibox.Phone.Current)) { _notch?.ShowAlert(new AiAlert("phone", alert.App, alert.Title, alert.Detail, PhoneAlertIcon.Read(alert.IconPng, alert.App), null) { Seconds = 12 }); }
        });
        services.Ibox.LoginStateChanged += (_, state) => Dispatcher.BeginInvoke(() =>
        {
            var alert = new Services.AiAlert(Domain.Agent.NotchSources.Telegram, "Telegram", state.Title, state.Detail, Services.BrandIcons.Telegram, null)
            { Seconds = 5, Open = ShowWindow };
            if (_notch is not null) { _notch.ShowAlert(alert); }
            else if (services.Settings.Current.Ui.Notch.Enabled && Services.Ecosystem.IbarRunning())
            {
                _ = RelayTelegramStatusAsync(state);
            }
        });

        // Visual check of a test copy only (own data folder): cycles the notch through the states.
        if (InstanceSuffix.Length > 0 && Environment.GetEnvironmentVariable("JACKIVPN_NOTCH_DEMO") == "1")
        {
            var step = 0;
            var demo = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            demo.Tick += (_, _) =>
            {
                var (state, mode) = (step++ % 7) switch
                {
                    0 => (Domain.Connection.ConnectionState.Connecting, Domain.Visuals.VisualMode.Normal),
                    1 => (Domain.Connection.ConnectionState.Connected, Domain.Visuals.VisualMode.Normal),
                    2 => (Domain.Connection.ConnectionState.Connected, Domain.Visuals.VisualMode.Gaming),
                    3 => (Domain.Connection.ConnectionState.Connected, Domain.Visuals.VisualMode.Eco),
                    4 => (Domain.Connection.ConnectionState.Connected, Domain.Visuals.VisualMode.Streaming),
                    5 => (Domain.Connection.ConnectionState.Connected, Domain.Visuals.VisualMode.Work),
                    _ => (Domain.Connection.ConnectionState.Disconnected, Domain.Visuals.VisualMode.Normal),
                };
                _notch?.Update(new Domain.Connection.ConnectionStatus
                {
                    State = state,
                    ProfileName = "🇩🇪 Germany · Reality",
                    ExitCountryName = "Germany",
                    ExitCountryCode = "DE",
                    LatencyMs = 84,
                    Mode = Domain.Connection.ConnectionMode.Tun,
                    ConnectedSinceUtc = DateTimeOffset.UtcNow.AddMinutes(-17),
                }, mode);
                _notch?.DemoExpand(step % 7 == 4);
                if (step > 2 && _notch is not null)
                {
                    _notch.SuppressSound = true;
                }
            };
            demo.Start();
        }
    }

    private async Task RelayTelegramStatusAsync(Application.Account.TelegramSignInState state)
    {
        try
        {
            await Agent.NotchHook.SendAsync(new Domain.Agent.NotchMessage
            {
                Source = Domain.Agent.NotchSources.Telegram,
                Kind = Domain.Agent.NotchMessage.Tell,
                Title = state.Title,
                Detail = state.Detail,
            }, Domain.Agent.NotchBridge.PipeName(Environment.UserName), _services!.Lifetime);
        }
        catch (Exception ex) when (ex is System.IO.IOException or TimeoutException or OperationCanceledException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            _services?.Logger.LogDebug("Telegram status could not reach IBAR ({Reason})", ex.GetType().Name);
        }
    }

    /// <summary>Re-attach to a TUN session the service kept running (app closed or crashed while connected).</summary>
    private async Task<bool> TryAdoptServiceTunnelAsync()
    {
        // A test copy on its own data folder never takes over the installed app's tunnel.
        if (_services is null || InstanceSuffix.Length > 0 || _services.Service.QueryScm() != ServiceAvailability.Running)
        {
            return false;
        }

        var backend = new ServiceTunnelBackend(_services.Service.ConnectNewClientAsync, _services.LoggerFactory.CreateLogger("JackiVpn.Session"));
        try
        {
            var status = await backend.AttachAsync(_services.Lifetime);
            if (await _services.Orchestrator.TryAdoptAsync(backend, status, _services.Lifetime))
            {
                return true;
            }
        }
        catch (Exception ex) when (ex is Ipc.ServiceUnavailableException or Ipc.IpcRemoteException or OperationCanceledException)
        {
            _services.Logger.LogDebug("No running tunnel to re-attach to: {Error}", ex.Message);
        }

        await backend.DisposeAsync();
        return false;
    }

    /// <summary>The window in use: the Mini view or the full (Pro) window. Only one exists outside a switch.</summary>
    private Window? CurrentWindow => (Window?)_mini ?? _window;

    private MainWindow CreateMainWindow()
    {
        var w = new MainWindow(_vm!) { CloseToTray = () => _services!.Settings.Current.Ui.CloseToTray };
        w.Closed += OnWindowClosed;
        w.OnScreenChanged += OnWindowOnScreen;
        return w;
    }

    private MiniWindow CreateMiniWindow()
    {
        var services = _services!;
        var ui = services.Settings.Current.Ui;
        var w = new MiniWindow(_vm!, ui.MiniBounds, ui.MiniOnTop) { CloseToTray = () => services.Settings.Current.Ui.CloseToTray };
        w.Closed += OnWindowClosed;
        w.OnScreenChanged += OnWindowOnScreen;
        w.PinnedChanged += (_, on) => services.Settings.Update(s => s with { Ui = s.Ui with { MiniOnTop = on } });
        w.BoundsCommitted += (_, b) => SaveMiniBounds(b);
        return w;
    }

    private void SaveMiniBounds(WindowBounds b)
    {
        if (Volatile.Read(ref _exiting) == 0 && _services is { } services && services.Settings.Current.Ui.MiniBounds != b)
        {
            services.Settings.Update(s => s with { Ui = s.Ui with { MiniBounds = b } });
        }
    }

    /// <summary>The window in use was closed by the user (not hidden to the tray, not a view switch): the app exits.</summary>
    private void OnWindowClosed(object? sender, EventArgs e) => _ = ExitAsync();

    /// <summary>Either window came on or left the screen: the app counts as shown while any of them is.</summary>
    private void OnWindowOnScreen(object? sender, bool shown) => ApplyOnScreen();

    private void ApplyOnScreen()
    {
        var any = _window is { OnScreen: true } || _mini is { OnScreen: true };
        Motion.SetMainWindowShown(any); // the main window also sets it for itself; this is the app-wide answer
        OnMainWindowOnScreen(any);
    }

    /// <summary>
    /// Mini view ⇄ Pro view: the new window is shown first, then the old one fades and is closed for good (its pages,
    /// timers and animations go with it). The connection is not touched; both windows use the same view models.
    /// </summary>
    private async Task SwitchViewAsync(bool mini)
    {
        if (_switching || _vm is null || _services is null || Volatile.Read(ref _exiting) != 0)
        {
            return;
        }

        if (mini == _mini is not null)
        {
            ShowWindow();
            return;
        }

        _switching = true;
        try
        {
            var old = CurrentWindow;
            Window next = mini ? _mini = CreateMiniWindow() : _window = CreateMainWindow();
            MainWindow = next;
            _services.Settings.Update(s => s with { Ui = s.Ui with { MiniView = mini } });
            next.Show();
            next.Activate();

            if (old is not null)
            {
                if (!Motion.Reduced && old.IsVisible && old.Content is UIElement content)
                {
                    content.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(140)));
                    await Task.Delay(150);
                }

                old.Closed -= OnWindowClosed;
                switch (old)
                {
                    case MainWindow m:
                        m.OnScreenChanged -= OnWindowOnScreen;
                        m.AllowClose = true;
                        _window = null;
                        break;
                    case MiniWindow m:
                        m.OnScreenChanged -= OnWindowOnScreen;
                        m.AllowClose = true;
                        _mini = null;
                        break;
                }

                old.Close();
            }

            ApplyOnScreen();
        }
        finally
        {
            _switching = false;
        }
    }

    private void ShowWindow()
    {
        if (CurrentWindow is not { } window)
        {
            return;
        }

        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            _services?.NetworkMonitor.NotifyResume();
        }
    }

    /// <summary>Windows logoff / shutdown: tear down synchronously so the system proxy is restored before we die.</summary>
    private void OnSessionEnding(object? sender, SessionEndingCancelEventArgs e)
    {
        if (_services is null)
        {
            return;
        }

        try
        {
            Task.Run(() => _services.Orchestrator.DisconnectAsync()).Wait(TimeSpan.FromSeconds(10));
        }
        catch (AggregateException ex)
        {
            _services.Logger.LogError("Disconnect during session end failed: {Error}", ex.GetBaseException().Message);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _services?.Logger.LogError("Unhandled UI exception: {Error}", SecretRedactor.Redact(e.Exception.ToString()));
        _vm?.ShowToast("Unexpected error", SecretRedactor.Redact(e.Exception.Message), warning: true);
        e.Handled = true;
    }

    /// <summary>
    /// Last chance before the process dies: never leave the system proxy pointing at a dead port unless the
    /// user asked for fail-closed behaviour (kill switch). Cores die with us (job object).
    /// </summary>
    private void OnFatalException(object sender, UnhandledExceptionEventArgs e)
    {
        try
        {
            _services?.Logger.LogCritical("Fatal exception: {Error}", SecretRedactor.Redact(e.ExceptionObject.ToString() ?? "?"));
            if (_services is { } s && !s.Settings.Current.KillSwitch.Enabled)
            {
                s.SystemProxy.Restore();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nothing more can be done; the journal makes the next start restore the proxy.
        }
    }

    private async Task ExitAsync()
    {
        if (_mini is not null)
        {
            SaveMiniBounds(_mini.Bounds); // before the settings store goes away with the services
        }

        if (Interlocked.Exchange(ref _exiting, 1) != 0)
        {
            return;
        }

        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _activity?.Dispose();
        _gameArrivals?.Dispose();
        PhoneBluetooth.Dispose();
        _notch?.Close();
        _notch = null;
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Hide();
        }

        if (_mini is not null)
        {
            _mini.AllowClose = true;
            _mini.Hide();
        }

        try
        {
            if (_services is not null)
            {
                await _services.DisposeAsync();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Logged by the components; the journal covers anything left half-done.
            System.Diagnostics.Debug.WriteLine(ex);
        }

        _tray?.Dispose();
        _window?.Close();
        _mini?.Close();
        _activate?.Set();
        _activate?.Dispose();
        _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        Shutdown();
    }
}
