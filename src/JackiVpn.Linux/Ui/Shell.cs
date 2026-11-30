using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using JackiVpn.Application.Connection;
using JackiVpn.Application.Notifications;
using JackiVpn.Domain.Connection;
using static JackiVpn.Linux.Ui.Ui;

namespace JackiVpn.Linux.Ui;

public sealed class GuiApp : Avalonia.Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        // Fluent controls (toggles, combo highlights, focus) in the Windows app's accent; the palette follows the
        // saved choice (System / Light / Dark) as soon as the settings are loaded.
        Look.Apply(Domain.Settings.AppTheme.System);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Shell();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>One page of the window (built on first visit, refreshed on every visit).</summary>
public abstract class Page(Shell shell) : UserControl
{
    private readonly List<Action> _undo = [];
    private bool _built;

    /// <summary>Forget the built page (theme changed): undo its event subscriptions; it builds again on the next visit.</summary>
    public virtual void Reset()
    {
        foreach (var undo in _undo)
        {
            undo();
        }

        _undo.Clear();
        _built = false;
        Content = null;
    }

    /// <summary>Registers how to undo a subscription made while building (run by <see cref="Reset"/>).</summary>
    protected void Track(Action undo) => _undo.Add(undo);

    protected Shell Shell { get; } = shell;

    protected LinuxServices S => Shell.Services;

    public abstract string Title { get; }

    public abstract string Glyph { get; }

    protected abstract Control Build();
    protected virtual bool ScrollContent => true;

    public virtual void OnShown()
    {
    }

    public void Show()
    {
        if (!_built)
        {
            _built = true;
            var body = Build();
            Content = this is OptionsPage ? SectionTabs.Create(body) : ScrollContent ? new ScrollViewer
            {
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                Content = new Border { Padding = new Thickness(20, 8, 30, 30), Child = body },
            } : body;
        }

        OnShown();
    }

    /// <summary>Runs UI work safely: errors become a warning toast instead of crashing the window.</summary>
    protected async Task Guard(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Shell.Toast("Something went wrong", Security.SecretRedactor.Redact(ex.Message), warning: true);
        }
    }
}

/// <summary>
/// The main window, laid out like the Windows app: an icon rail (logo, page tiles, profile), a top bar with the page
/// title, the protection line, the status pill, notifications and the light/dark switch, the page below, toasts in
/// the bottom-right corner. A theme change rebuilds the chrome and the pages with the new palette.
/// </summary>
public sealed class Shell : Window, INotificationSink
{
    private readonly Dictionary<Page, Border> _nav = [];
    private Control _accountRail = new Panel();
    private readonly ContentControl _profileAvatar = new();
    private bool _accountWatch;
    private readonly ContentControl _host = new();
    private readonly StackPanel _toasts = new() { Spacing = 8, Width = 350, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 22, 22) };
    private readonly List<(string Title, string Message, bool Warning, DateTime At)> _notices = [];
    private Page[] _pages;
    private Ellipse _dot = new();
    private Ellipse _taglineDot = new();
    private TextBlock _pill = new();
    private TextBlock _title = new();
    private TextBlock _tagline = new();
    private Border _badge = new();
    private TextBlock _badgeText = new();
    private int _unread;
    private Page? _current;
    private bool _closing;
    private readonly StartupMark _startupMark = new();
    private bool _showingSplash = true;
    internal BluetoothPhoneClient PhoneBluetooth { get; } = new();
    private readonly Domain.Bar.PhoneInbox _phoneInbox = new();
    private readonly Grid _drawer = new() { IsVisible = false };
    private Action? _drawerClosed;
    private ContentControl? _drawerBody;

    public Shell()
    {
        Title = "IBOX";
        Width = 1320;
        Height = 880;
        MinWidth = 1024;
        MinHeight = 700;
        FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Services = new LinuxServices(this, () => true);
        Lifetime = new CancellationTokenSource();
        _ = Services.Privacy.StartAsync(Lifetime.Token);

        _pages = CreatePages();
        BuildChrome();
        Look.Changed += (_, _) =>
        {
            if (!IsReady) { return; }
            // Pages keep controls made with the old palette: make them again with the new one.
            var index = _current is { } shown ? Array.IndexOf(_pages, shown) : 0;
            foreach (var page in _pages)
            {
                page.Reset();
            }

            _pages = CreatePages();
            if (_setup?.Parent is Panel oldRoot) { oldRoot.Children.Remove(_setup); }
            BuildChrome();
            if (_setup is not null && Content is Grid tourRoot) { Grid.SetColumnSpan(_setup,2); tourRoot.Children.Add(_setup); _setup.RefreshAppearance(); }
            Navigate(_pages[Math.Max(0, index)]);
        };
        Services.Orchestrator.StatusChanged += (_, st) => Dispatcher.UIThread.Post(() => ShowStatus(st));
        Services.Accounts.Changed += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (!IsReady) { return; }
            // Another profile (or a new name/avatar): its settings and avatar everywhere.
            foreach (var page in _pages)
            {
                page.Reset();
            }

            var index = _current is { } shown ? Array.IndexOf(_pages, shown) : 0;
            _pages = CreatePages();
            BuildChrome();
            Navigate(_pages[Math.Max(0, index)]);
        });
        Services.Settings.Changed += (_, s) => Dispatcher.UIThread.Post(() =>
        {
            if (s.Ui.Theme != Look.Choice)
            {
                Look.Apply(s.Ui.Theme);
            }
        });
        Opened += async (_, _) =>
        {
            // Whole-system mode: the one password of the session is asked now, when the app opens, not on connect.
            _ = Services.PrepareTunAsync(Lifetime.Token);
            await StartAsync();
        };
        if (Environment.GetEnvironmentVariable("IBOX_RENDER_DEBUG") == "1")
        {
            RendererDiagnostics.DebugOverlays = Avalonia.Rendering.RendererDebugOverlays.Fps | Avalonia.Rendering.RendererDebugOverlays.DirtyRects;
        }
        Closing += OnClosing;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _drawer.IsVisible) { CloseDrawer(); e.Handled = true; }
        };
        // Minimized: the memory nobody looks at goes back to the system (managed heap compacted, native heap trimmed).
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty && WindowState == WindowState.Minimized)
            {
                DispatcherTimer.RunOnce(() =>
                {
                    if (WindowState == WindowState.Minimized)
                    {
                        ReleaseMemory();
                    }
                }, TimeSpan.FromSeconds(4));
            }
        };
        Navigate(_pages[0]);
        MinWidth = 240;
        MinHeight = 160;
        Width = 240;
        Height = 160;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        Content = _startupMark;
    }

    public LinuxServices Services { get; }

    private static void ReleaseMemory()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        if (OperatingSystem.IsLinux())
        {
            try
            {
                _ = MallocTrim(0);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // not glibc (musl): nothing to trim
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "malloc_trim")]
    private static extern int MallocTrim(nuint pad);

    public CancellationTokenSource Lifetime { get; }

    public DashboardPage Dashboard { get; private set; } = null!;

    public ServersPage Servers { get; private set; } = null!;

    public SubscriptionsPage Subscriptions { get; private set; } = null!;

    private Page[] CreatePages()
    {
        Dashboard = new DashboardPage(this);
        Servers = new ServersPage(this);
        Subscriptions = new SubscriptionsPage(this);
        return
        [
            new WorkspacePage(this, "Home", Dashboard.Glyph, Dashboard, new UsagePage(this)),
            new WorkspacePage(this, "Servers", Servers.Glyph, Servers, Subscriptions),
            new WorkspacePage(this, "Routing", Icons.Routing, new RoutingPage(this), new DnsPage(this), new NetworkPage(this), new UsagePage(this, true)),
            new WorkspacePage(this, "Settings", Icons.Settings, new SettingsPage(this), new AdvancedPage(this), new AutomationsPage(this), new LogsPage(this), new AboutPage(this)),
        ];
    }

    public event EventHandler? Ready;

    public bool IsReady { get; private set; }

    private void BuildChrome()
    {
        (_profileAvatar.Parent as Panel)?.Children.Remove(_profileAvatar);
        _profileAvatar.Content = ProfilesUi.Avatar(Services.Accounts, Services.Accounts.Active, 36, Services.Ibox.PhotoPath);
        if (IsReady && _showingSplash)
        {
            _showingSplash = false;
            WindowDecorations = WindowDecorations.Full;
            TransparencyLevelHint = [];
            MinWidth = 1024;
            MinHeight = 700;
            Width = 1320;
            Height = 880;
            if (Screens.ScreenFromWindow(this) is { WorkingArea: var area })
            {
                Position = new PixelPoint(area.X + Math.Max(0, (area.Width - (int)(Width * RenderScaling)) / 2), area.Y + Math.Max(0, (area.Height - (int)(Height * RenderScaling)) / 2));
            }
        }
        CloseDrawer();
        (_drawer.Parent as Panel)?.Children.Remove(_drawer);
        // The page host and the toast stack survive a rebuild: take them out of the old layout first.
        _toasts.Children.Clear();
        (_toasts.Parent as Panel)?.Children.Remove(_toasts);
        (_host.Parent as Panel)?.Children.Remove(_host);
        Background = B(Ui.Window);
        Foreground = B(Text);
        _nav.Clear();

        // Icon rail
        var navList = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
        foreach (var page in _pages)
        {
            var item = NavItem(page);
            _nav[page] = item;
            navList.Children.Add(item);
        }

        var profile = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(6),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { _profileAvatar, Icon(Icons.Chevron, 10, Muted, 2) },
            },
        };
        ToolTip.SetTip(profile, Services.Accounts.Active is { } who ? "Profile: " + who.Name : "Profile");
        profile.Click += (_, _) => ProfilesUi.ShowPicker(this, profile);
        // The IBOX account: one click to the subscription and to music.
        Button AccountButton(string icon, string tip, int tab)
        {
            var b = new Button
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(8),
                Content = Icon(icon, 20, Text2),
            };
            ToolTip.SetTip(b, tip);
            Avalonia.Automation.AutomationProperties.SetName(b, tip);
            b.Click += (_, _) => AccountWindow.Open(this, Services.Ibox, tab);
            return b;
        }

        var account = new StackPanel
        {
            IsVisible = Services.Ibox.SignedIn,
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 4),
            Children =
            {
                AccountButton(Icons.User, "My subscription", AccountWindow.SubscriptionTab),
                AccountButton(Icons.Music, "Music", AccountWindow.MusicTab),
            },
        };
        _accountRail = account;
        if (!_accountWatch)
        {
            // Only signed in with Telegram: music and the subscription manager.
            _accountWatch = true;
            Services.Ibox.SignInChanged += (_, _) => Dispatcher.UIThread.Post(() => _accountRail.IsVisible = Services.Ibox.SignedIn);
            Services.Ibox.AvatarChanged += (_, _) => Dispatcher.UIThread.Post(() => _profileAvatar.Content = ProfilesUi.Avatar(Services.Accounts, Services.Accounts.Active, 36, Services.Ibox.PhotoPath));
        }

        var railDock = new DockPanel();
        DockPanel.SetDock(profile, Dock.Bottom);
        railDock.Children.Add(profile);
        DockPanel.SetDock(account, Dock.Bottom);
        railDock.Children.Add(account);
        railDock.Children.Add(new Grid { Children = { navList } });
        var rail = new Border { Child = railDock, Padding = new Thickness(12, 8, 12, 16), Background = B(Look.P.Sidebar), CornerRadius = new CornerRadius(22) };
        var logo = Wordmark(24);
        logo.HorizontalAlignment = HorizontalAlignment.Center;
        logo.Margin = new Thickness(0, 28, 0, 22);
        var left = new DockPanel { Width = 188, Margin = new Thickness(14, 14, 0, 14), Background = B(Look.P.Sidebar) };
        DockPanel.SetDock(logo, Dock.Top);
        left.Children.Add(logo);
        left.Children.Add(rail);

        // Top bar
        _dot = new Ellipse { Width = 9, Height = 9, Fill = B(Muted), VerticalAlignment = VerticalAlignment.Center };
        _pill = new TextBlock { Text = "VPN Off", FontSize = 13.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var pill = Pill(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _dot, _pill } });
        pill.Margin = new Thickness(0, 0, 12, 0);
        _badgeText = new TextBlock { FontSize = 10, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _badge = new Border { Background = B(Danger), CornerRadius = new CornerRadius(8), MinWidth = 16, Height = 16, Padding = new Thickness(4, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -2, -2, 0), IsHitTestVisible = false, IsVisible = _unread > 0, Child = _badgeText };
        _badgeText.Text = _unread.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Button? bell = null;
        bell = RoundButton(Icons.Bell, () => ShowNotices(bell!), "Notifications");
        var bellHost = new Grid { Margin = new Thickness(0, 0, 12, 0), Children = { bell, _badge } };
        var theme = RoundButton(Look.P.IsLight ? Icons.Moon : Icons.Sun, () =>
        {
            var next = Look.P.IsLight ? Domain.Settings.AppTheme.Dark : Domain.Settings.AppTheme.Light;
            Services.Settings.Update(x => x with { Ui = x.Ui with { Theme = next } });
        }, "Light / dark");
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Children = { pill, bellHost, theme } };
        _title = new TextBlock { FontSize = 30, FontWeight = FontWeight.SemiBold, Foreground = B(Text), Text = _current?.Title ?? "Dashboard" };
        _taglineDot = new Ellipse { Width = 9, Height = 9, Fill = B(Muted), Margin = new Thickness(1, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _tagline = new TextBlock { FontSize = 14, Foreground = B(Text2), Text = "Not protected" };
        var titles = new StackPanel
        {
            Margin = new Thickness(12, 0, 0, 0),
            Children = { _title, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Margin = new Thickness(0, 4, 0, 0), Children = { _taglineDot, _tagline } } },
        };
        _releaseChip = Ghost("Explore release", () => ShowDrawer("IBOX releases", new UpdateReviewView(this)));
        _releaseChip.IsVisible = Services.Updates?.ShouldOffer == true;
        _releaseChip.Margin = new Thickness(0,0,12,0); right.Children.Insert(0,_releaseChip);
        var top = new DockPanel { Margin = new Thickness(20, 24, 30, 10) };
        DockPanel.SetDock(right, Dock.Right);
        top.Children.Add(right);
        top.Children.Add(titles);
        var main = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        main.Children.Add(top);
        main.Children.Add(_host);

        var glow = new Rectangle
        {
            IsHitTestVisible = false,
            Fill = new RadialGradientBrush
            {
                Center = new RelativePoint(0.75, 0.05, RelativeUnit.Relative),
                GradientOrigin = new RelativePoint(0.75, 0.05, RelativeUnit.Relative),
                RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative),
                RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative),
                GradientStops = { new GradientStop(WithAlpha(Accent, Look.P.IsLight ? 0.06 : 0.09), 0), new GradientStop(Colors.Transparent, 1) },
            },
        };
        var content = new Grid { Children = { glow, main, _toasts } };
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        root.Children.Add(left);
        Grid.SetColumn(content, 1);
        root.Children.Add(content);
        Grid.SetColumnSpan(_drawer, 2);
        root.Children.Add(_drawer);
        Content = root;
        ShowStatus(Services.Orchestrator.Status);
    }

    public void Navigate(Page page)
    {
        if (!_pages.Contains(page) && _pages.OfType<WorkspacePage>().FirstOrDefault(w => w.Contains(page)) is { } workspace)
        {
            Navigate(workspace);
            workspace.Select(page);
            return;
        }
        _current = page;
        foreach (var (p, item) in _nav)
        {
            StyleNav(item, p == page);
        }

        _title.Text = page.Title;
        _host.Content = page;
        if (IsReady)
        {
            page.Show();
        }
    }

    public void ShowProfile(Control content)
    {
        _current = null;
        foreach (var item in _nav.Values) { StyleNav(item, false); }
        _title.Text = "Profile";
        _host.Content = new ScrollViewer { Content = new Border { Padding = new Thickness(28), MaxWidth = 780, Child = content } };
    }

    public void ShowDrawer(string title, Control content, Action? closed = null)
    {
        CloseDrawer();
        _drawerClosed = closed;
        var backdrop = new Button { Background = new SolidColorBrush(Color.FromArgb(100, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        backdrop.Click += (_, _) => CloseDrawer();
        var panel = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var close = Ghost("Close", CloseDrawer);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(T(title, 22, FontWeight.SemiBold));
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        _drawerBody = new ContentControl { Content = content, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        panel.Children.Add(_drawerBody);
        _drawer.Children.Add(backdrop);
        _drawer.Children.Add(new Border { Width = 560, MaxWidth = Width - 120, HorizontalAlignment = HorizontalAlignment.Right, Background = B(CardBg), Padding = new Thickness(24), Child = panel });
        _drawer.IsVisible = true;
        close.Focus();
    }

    public void CloseDrawer()
    {
        _drawer.IsVisible = false;
        if (_drawerBody is not null) { _drawerBody.Content = null; _drawerBody = null; }
        _drawer.Children.Clear();
        var closed = _drawerClosed;
        _drawerClosed = null;
        closed?.Invoke();
    }

    private void ShowNotices(Control anchor)
    {
        _unread = 0;
        _badge.IsVisible = false;
        var list = new StackPanel { Spacing = 12, Width = 330 };
        list.Children.Add(new DockPanel
        {
            Children =
            {
                new TextBlock { Text = "Notifications", FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = B(Text) },
            },
        });
        if (_notices.Count == 0)
        {
            list.Children.Add(Hint("Nothing new."));
        }

        foreach (var n in Enumerable.Reverse(_notices).Take(20))
        {
            var color = n.Warning ? Warning : Accent;
            list.Children.Add(new DockPanel
            {
                Children =
                {
                    new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 12, 0), Background = B(color, 0.16), VerticalAlignment = VerticalAlignment.Top, [DockPanel.DockProperty] = Dock.Left, Child = new TextBlock { Text = n.Warning ? "!" : "i", Foreground = B(color), FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } },
                    new TextBlock { Text = n.At.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), FontSize = 11, Foreground = B(Muted), [DockPanel.DockProperty] = Dock.Right, Margin = new Thickness(8, 2, 0, 0) },
                    new StackPanel { Children = { T(n.Title, 13, FontWeight.SemiBold), T(n.Message, 12, color: Text2) } },
                },
            });
        }

        var flyout = new Flyout { Content = new Border { Padding = new Thickness(4), Child = new ScrollViewer { MaxHeight = 420, Content = list } }, Placement = PlacementMode.BottomEdgeAlignedRight };
        flyout.ShowAt(anchor);
    }

    private void StyleNav(Border item, bool selected)
    {
        item.Background = selected ? AccentGradientVertical() : Brushes.Transparent;
        item.BorderBrush = Brushes.Transparent;
        item.BoxShadow = default;
        if (item.Child is StackPanel content && content.Children[0] is Viewbox icon && icon.Child is Canvas c && c.Children[0] is Avalonia.Controls.Shapes.Path path)
        {
            path.Stroke = selected ? Brushes.White : B(Text2);
        }
    }

    private static LinearGradientBrush AccentGradientVertical() => new()
    {
        StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Look.P.Accent, 0), new GradientStop(Look.P.Accent, 1) },
    };

    public void Show(AppNotification notification) => Dispatcher.UIThread.Post(() => Toast(notification.Title, notification.Message,
        warning: notification.Category is Domain.Settings.NotificationCategory.ConnectionFailed or Domain.Settings.NotificationCategory.CoreCrashed or Domain.Settings.NotificationCategory.KillSwitchActivated or Domain.Settings.NotificationCategory.SubscriptionExpired or Domain.Settings.NotificationCategory.TrafficAlmostFinished or Domain.Settings.NotificationCategory.AutomaticFailover,
        success: notification.Category == Domain.Settings.NotificationCategory.Connected));

    public void Toast(string title, string message, bool warning = false, bool success = false)
    {
        _notices.Add((title, message, warning, DateTime.Now));
        if (_notices.Count > 50)
        {
            _notices.RemoveAt(0);
        }

        _unread++;
        _badgeText.Text = _unread.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _badge.IsVisible = true;
        var color = warning ? Warning : success ? Success : Accent;
        var toast = new Border
        {
            Background = CardFill,
            BorderBrush = B(Ui.Border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12),
            BoxShadow = ClayShadow(raised: true),
            Child = new DockPanel
            {
                Children =
                {
                    new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(0, 0, 12, 0), Background = B(color, 0.16), VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = warning ? "!" : "i", Foreground = B(color), FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } },
                    new StackPanel { Children = { T(title, 13, FontWeight.SemiBold), T(message, 12, color: Text2) } },
                },
            },
        };
        while (_toasts.Children.Count >= 3) { _toasts.Children.RemoveAt(0); }
        _toasts.Children.Add(toast);
        DispatcherTimer.RunOnce(() => _toasts.Children.Remove(toast), TimeSpan.FromSeconds(warning ? 7 : 4.5));
    }

    /// <summary>The first-start tour (also from About); ending it with nothing set up opens Subscriptions.</summary>
    private Task FirstRunAsync(bool tour) => ShowTourAsync();

    private Button _releaseChip = new();
    private EasySetupView? _setup;
    public async Task ShowTourAsync()
    {
        if (_setup is not null || Content is not Grid root) { return; }
        _setup = new EasySetupView(this);
        KeyboardNavigation.SetTabNavigation(_setup, KeyboardNavigationMode.Cycle);
        Grid.SetColumnSpan(_setup, 2); _setup.ZIndex = 200; _drawer.ZIndex = 300;
        root.Children.Add(_setup); _setup.Focusable = true; _setup.Focus();
        await _setup.Completion;
    }
    internal async Task FinishSetupAsync(EasySetupView view)
    {
        if (Content is not Grid root || !ReferenceEquals(view, _setup)) { return; }
        if (!Services.Settings.Current.Ui.ReduceMotion)
        {
            view.Transitions = [new Avalonia.Animation.DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(500) }]; view.Opacity = 0;
            foreach (var child in root.Children.Where(c => !ReferenceEquals(c, view)))
            {
                child.Opacity = 0;
                child.Transitions = [new Avalonia.Animation.DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(650), Delay = TimeSpan.FromMilliseconds(Grid.GetColumn(child) * 100) }];
                Dispatcher.UIThread.Post(() => child.Opacity = 1);
            }
            await Task.Delay(520, Lifetime.Token);
        }
        root.Children.Remove(view); _setup = null;
    }
    /// <summary>A small modal text prompt (rename, …). Null when cancelled.</summary>
    public async Task<string?> PromptAsync(string title, string label, string? value)
    {
        var box = new TextBox { Text = value ?? string.Empty, Width = 360 };
        var dialog = new Window { Title = title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, Background = B(CardBg), WindowStartupLocation = WindowStartupLocation.CenterOwner };
        string? result = null;
        var ok = Primary("OK", () => { result = box.Text; dialog.Close(); });
        var cancel = Ghost("Cancel", () => dialog.Close());
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children = { T(label), box, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } } },
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                result = box.Text;
                dialog.Close();
            }
        };
        await dialog.ShowDialog(this);
        return result;
    }

    public async Task<bool> ConfirmAsync(string title, string message, string yes)
    {
        var dialog = new Window { Title = title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, Background = B(CardBg), WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var result = false;
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 14,
            MaxWidth = 420,
            Children =
            {
                T(message),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Ghost("Cancel", () => dialog.Close()), Primary(yes, () => { result = true; dialog.Close(); }) },
                },
            },
        };
        await dialog.ShowDialog(this);
        return result;
    }

    private Border NavItem(Page page)
    {
        var item = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 58,
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
            Padding = new Thickness(14, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center,
                Children = { Icon(page.Glyph, 21, Text2, 1.8), T(page.Title, 14, FontWeight.SemiBold) },
            },
        };
        ToolTip.SetTip(item, page.Title);

        // Screen readers name it; Tab reaches it and Enter or Space opens the page.
        Avalonia.Automation.AutomationProperties.SetName(item, page.Title);
        item.Focusable = true;
        item.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space)
            {
                e.Handled = true;
                Navigate(page);
            }
        };
        item.GotFocus += (_, _) => item.BorderBrush = B(Accent);
        item.LostFocus += (_, _) => item.BorderBrush = _current == page ? B(Accent, 0.6) : Brushes.Transparent;
        item.PointerEntered += (_, _) =>
        {
            if (_current != page)
            {
                item.Background = B(TileBg);
            }
        };
        item.PointerExited += (_, _) =>
        {
            if (_current != page)
            {
                item.Background = Brushes.Transparent;
            }
        };
        item.PointerPressed += (_, _) => Navigate(page);
        return item;
    }

    /// <summary>The IBOX wordmark (vector, from assets/brand/ibox-wordmark.svg): four bars for the I, the blue pixel in the O.</summary>
    public static Viewbox Wordmark(double height)
    {
        Avalonia.Controls.Shapes.Path P(string data) => new() { Data = Geometry.Parse(data), Fill = B(Text) };
        return new Viewbox
        {
            Height = height,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new Canvas
            {
                Width = 515,
                Height = 127,
                Children =
                {
                    P("M1 0H13V127H1Z M19 0H29V127H19Z M38 0H45V127H38Z M62 0H68V127H62Z"),
                    P("F0 M96 0H176Q190 0 190 14V50H204Q218 50 218 64V97Q218 127 188 127H96ZM123 27H163V50H123ZM123 73H191V100H123Z"),
                    P("M272 0H368V127H250Q242 127 242 119V30H269V100H341V27H272Z"),
                    // Both strokes of the X wound the same way so their overlap stays filled.
                    P("F1 M416 0H448L514 127H482Z M376 127L479 0H511L408 127Z"),
                    new Rectangle { Width = 22, Height = 22, Fill = B(Color.Parse("#3D9BFF")), [Canvas.LeftProperty] = 309, [Canvas.TopProperty] = 53 },
                },
            },
        };
    }

    private Notch? _notch;

    /// <summary>The notch follows its setting and mirrors the connection and what is playing.</summary>
    private void SyncNotch(Domain.Settings.NotchSettings n)
    {
        if (n.Enabled && _notch is null)
        {
            _notch = new Notch(this);
            Services.NowPlaying.Start();
            _notch.Apply(n);
            _notch.Update(Services.Orchestrator.Status);
            _notch.SetNowPlaying(Services.NowPlaying.Current);
            _notch.Show();
        }
        else if (!n.Enabled && _notch is not null)
        {
            _notch.Close();
            _notch = null;
        }
        else
        {
            _notch?.Apply(n);
        }
    }

    private void ShowStatus(ConnectionStatus st)
    {
        var color = st.State switch
        {
            ConnectionState.Connected => Success,
            ConnectionState.Faulted => Danger,
            ConnectionState.Disconnected => Muted,
            _ => Warning,
        };
        _dot.Fill = _taglineDot.Fill = B(color);
        (_tagline.Text, _pill.Text) = st.State switch
        {
            ConnectionState.Connected => ("Secure • Fast • Stable", "VPN Connected"),
            ConnectionState.Faulted => ("Connection problem — open the dashboard", "VPN Error"),
            ConnectionState.Disconnected => ("Not protected", "VPN Off"),
            ConnectionState.Disconnecting => ("Disconnecting…", "Stopping…"),
            _ => ("Connecting…", "Connecting…"),
        };
    }

    private async Task StartAsync()
    {
        try
        {
            await Services.InitializeAsync(Lifetime.Token);
            Services.Updates.Changed += (_,_) => Dispatcher.UIThread.Post(() =>
            {
                if (Services.Updates.ShouldOffer && Services.Updates.Available is { } release) { _releaseChip.Content = "↑  IBOX " + release.VersionText + " · Explore release"; _releaseChip.IsVisible = true; }
                else { _releaseChip.IsVisible = false; }
            });
            _ = Services.Updates.RunAsync(Lifetime.Token);
            Look.Apply(Services.Settings.Current.Ui.Theme);
            await _startupMark.FinishAsync(Services.Settings.Current.Ui.ReduceMotion);
            IsReady = true;
            BuildChrome(); // the active profile's avatar is known now
            Navigate(_current ?? _pages[0]);
            Ready?.Invoke(this, EventArgs.Empty);
            _ = Task.Run(() => Services.SubscriptionService.RunAutoUpdateLoopAsync(TimeSpan.FromMinutes(1), Lifetime.Token));
            _ = Task.Run(() => Services.SubscriptionService.RunAccountMonitorAsync(Lifetime.Token));
            Services.SearchDnsIfNeeded();
            Services.Settings.Changed += (_, st) => Dispatcher.UIThread.Post(() => SyncNotch(st.Ui.Notch));
            Services.Settings.Changed += (_, _) => Services.Agent.Sync();
            Services.Agent.Sync();
            Services.Orchestrator.StatusChanged += (_, st) => Dispatcher.UIThread.Post(() => _notch?.Update(st));
            Services.NowPlaying.Changed += (_, item) => Dispatcher.UIThread.Post(() => _notch?.SetNowPlaying(item));
            Services.Ibox.Phone.Changed += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                foreach (var alert in _phoneInbox.Update(Services.Ibox.Phone.Current)) { _notch?.ShowPhone(alert.App + " · " + alert.Title, alert.Detail, alert.IconPng); }
            });
            PhoneBluetooth.Received += data => Dispatcher.UIThread.Post(() =>
            {
                if (data["kind"]?.ToString() == "notice") { _notch?.ShowPhone(data["title"]?.ToString() ?? "Phone", (data["text"]?.ToString() is { Length: > 0 } message ? message + "\n" : "") + "From iPhone · " + data["app"]?.ToString()); }
            });
            Services.Ibox.LoginStateChanged += (_, state) => Dispatcher.UIThread.Post(() => _notch?.ShowLoginState(state));
            SyncNotch(Services.Settings.Current.Ui.Notch);
            var tour = Application.Onboarding.Tour.ShouldShow(Services.Settings.Current.Ui.TourSeen, (await Services.ServersAsync(Lifetime.Token)).Count);
            if (tour || Services.Ibox.ShouldOfferSignIn)
            {
                // A fresh install: the short tour, then the optional Telegram sign-in, once the window has settled.
                DispatcherTimer.RunOnce(() => _ = FirstRunAsync(tour), TimeSpan.FromMilliseconds(700));
            }
            if (Services.Settings.Current.Startup.AutoConnect)
            {
                await Dashboard.ToggleAsync();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Toast("Could not start", Security.SecretRedactor.Redact(ex.Message) + " — details in " + Services.LogsDir, warning: true);
        }
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        e.Cancel = true;
        _closing = true;
        try
        {
            await Services.Orchestrator.DisconnectAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Services.Logger.LogWarningSafe(ex.Message);
        }
        finally
        {
            PhoneBluetooth.Dispose();
            _notch?.Close();
            await Lifetime.CancelAsync();
            await Services.DisposeAsync();
            Close();
        }
    }
}

internal static class LoggerExtensions
{
    public static void LogWarningSafe(this Microsoft.Extensions.Logging.ILogger logger, string message) =>
        Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(logger, "{Message}", Security.SecretRedactor.Redact(message));
}
