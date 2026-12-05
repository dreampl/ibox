using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using JackiVpn.Application.Connection;
using JackiVpn.Application.Health;
using JackiVpn.Domain.Connection;
using JackiVpn.Domain.Health;
using JackiVpn.Domain.Profiles;
using static JackiVpn.Linux.Ui.Ui;

namespace JackiVpn.Linux.Ui;

/// <summary>Every server, grouped by subscription, with search, tests, favourites and the same row actions as on Windows.</summary>
public sealed class ServersPage : Page
{
    private readonly Func<IReadOnlyList<ProxyProfile>, CancellationToken, Task> _probeServers;

    public ServersPage(Shell shell) : this(shell, (profiles, ct) => shell.Services.Health.TestAsync(profiles, new ProbeRequestOptions { Force = true }, ct)) { }

    internal ServersPage(Shell shell, Func<IReadOnlyList<ProxyProfile>, CancellationToken, Task> probeServers) : base(shell) => _probeServers = probeServers;

    private readonly StackPanel _list = new() { Spacing = 4 };
    private readonly Border _dual = Clay(new Panel(), new Thickness(16, 12), 16);
    private readonly TextBox _search = new() { PlaceholderText = "Search servers", Width = 320 };
    private readonly TextBlock _count = Caption(string.Empty);
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private Button? _testButton;
    private readonly OrbView _testOrb = new() { State = Domain.Visuals.OrbState.Searching, Tint = Accent, Width = 30, Height = 30, IsVisible = false, VerticalAlignment = VerticalAlignment.Center };
    private CancellationTokenSource? _testCts;
    private readonly HashSet<string> _testingIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _updatingGroups = new(StringComparer.Ordinal);
    private List<ProxyProfile> _all = [];
    private Dictionary<string, (string Name, bool Official, bool Nex)> _subs = [];
    private bool _renderQueued;

    public override string Title => "Servers";

    public override string Glyph => Icons.Servers;

    protected override Control Build()
    {
        _testButton = Ghost("Test visible", () => _ = TestVisibleAsync());
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                Ghost("Subscriptions", Shell.ShowSubscriptions),
                Ghost("Paste / Import…", ShowImport),
                Ghost("From clipboard", () => _ = ImportClipboardAsync()),
                Ghost("From file…", () => _ = ImportFileAsync()),
                _testOrb,
                _testButton,
            },
        };
        _search.TextChanged += (_, _) => Render();
        EventHandler<Application.Health.ProbeProgress> progress = (_, _) => Dispatcher.UIThread.Post(QueueRender);
        S.Health.Progress += progress;
        Track(() => S.Health.Progress -= progress);
        EventHandler<ConnectionStatus> status = (_, st) =>
        {
            if (st.State is ConnectionState.Connected or ConnectionState.Disconnected)
            {
                Dispatcher.UIThread.Post(QueueRender);
            }
        };
        S.Orchestrator.StatusChanged += status;
        Track(() => S.Orchestrator.StatusChanged -= status);
        EventHandler<Application.Subscriptions.SubscriptionUpdateReport> updated = (_, _) => Dispatcher.UIThread.Post(() => _ = LoadAsync());
        S.SubscriptionService.Updated += updated;
        Track(() => S.SubscriptionService.Updated -= updated);
        return new StackPanel
        {
            Children =
            {
                Header("Servers", "All your servers, grouped by subscription. Press Connect (or double-click) to use one; the green dot shows the one in use.", actions),
                new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = false, Children = { Right(_count), _search } },
                _list,
            },
        };
    }

    public override void OnShown()
    {
        _ = LoadAsync();
    }

    internal Control CompanyVpnCard() { RenderDual();return _dual; }
    private void ShowImport()
    {
        var input=new TextBox { AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=180,PlaceholderText="Subscription or configuration links" };var status=Hint("");
        var import=Primary("Import",()=>_=Guard(async()=>{ if(string.IsNullOrWhiteSpace(input.Text)) { status.Text="Paste a subscription or config first.";return; }await ImportTextAsync(input.Text);Shell.CloseDrawer(); }));
        Shell.ShowDialog("Paste / Import",new StackPanel { Spacing=16,Children={input,status,import} });
    }

    /// <summary>Dual VPN: a second VPN to a company or another server, next to IBOX (set up, on/off, status).</summary>
    private void RenderDual()
    {
        _dual.Margin = new Thickness(0, 0, 0, 12);
        var d = S.DualVpn.Current;
        var state = S.Orchestrator.State;
        var active = S.DualVpn.IsActive(state);
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { T(d.IsConfigured ? "Dual VPN · " + d.Name : "Dual VPN", 14, FontWeight.SemiBold) } };
        if (active)
        {
            title.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 8, Height = 8, Fill = B(Success), VerticalAlignment = VerticalAlignment.Center });
        }

        var status = Caption(d.IsConfigured
            ? d.KindLabel + " · " + S.DualVpn.Describe(state)
            : "A second VPN to your company or another server — WireGuard, IPsec (IKEv2 / L2TP) or Kerio. It works on its own or next to IBOX.");
        status.TextWrapping = TextWrapping.Wrap;
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        if (d is { Enabled: true, Kind: Domain.Usage.SecondVpnKind.Ipsec } && !active)
        {
            actions.Children.Add(Ghost("Connect", () => _ = Guard(async () =>
            {
                if (await S.DualVpn.ConnectAsync(Shell.Lifetime.Token) is { } problem)
                {
                    Shell.Toast("Dual VPN", problem, warning: true);
                }

                RenderDual();
            })));
        }

        if (d.IsConfigured)
        {
            actions.Children.Add(Toggle(d.Enabled, on => _ = Guard(async () =>
            {
                if (await S.DualVpn.SetEnabledAsync(on, Shell.Lifetime.Token) is { } problem)
                {
                    Shell.Toast("Dual VPN", problem, warning: true);
                }

                RenderDual();
            })));
        }

        actions.Children.Add(d.IsConfigured ? Ghost("Edit", () => _ = EditDualAsync()) : Primary("+ Add Dual VPN", () => _ = EditDualAsync()));
        var row = new DockPanel { LastChildFill = true };
        var tile = IconTile(Icons.Shield, Accent, 40, 17);
        tile.Margin = new Thickness(0, 0, 14, 0);
        DockPanel.SetDock(tile, Dock.Left);
        DockPanel.SetDock(actions, Dock.Right);
        row.Children.Add(tile);
        row.Children.Add(actions);
        row.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Children = { title, status } });
        _dual.Child = row;
    }

    private async Task EditDualAsync() => await Guard(async () =>
    {
        var servers = (await S.ServersAsync(Shell.Lifetime.Token)).ToList();
        if (await DualVpnDialog.EditAsync(Shell, S.DualVpn, servers))
        {
            Shell.Toast("Dual VPN", S.DualVpn.Current.IsConfigured ? S.DualVpn.Describe(S.Orchestrator.State) : "Removed.");
        }

        RenderDual();
    });

    public async Task LoadAsync() => await Guard(async () =>
    {
        var all = (await S.ServersAsync(Shell.Lifetime.Token)).ToList();
        var subs = (await S.Subscriptions.GetAllAsync(Shell.Lifetime.Token)).ToDictionary(s => s.Id, s => (s.Name, s.IsOfficial, s.IsNex), StringComparer.Ordinal);
        await Dispatcher.UIThread.InvokeAsync(() => { _all = all; _subs = subs; Render(); });
    });

    private void QueueRender()
    {
        if (_renderQueued)
        {
            return;
        }

        _renderQueued = true;
        DispatcherTimer.RunOnce(() =>
        {
            _renderQueued = false;
            Render();
        }, TimeSpan.FromMilliseconds(400));
    }

    private List<ProxyProfile> Visible()
    {
        var q = _search.Text?.Trim();
        return string.IsNullOrEmpty(q)
            ? _all
            : _all.Where(p => p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Protocol.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void Render()
    {
        _list.Children.Clear();
        var visible = Visible();
        _count.Text = $"{visible.Count} servers";
        if (_all.Count == 0)
        {
            _list.Children.Add(Card(new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    T("No servers yet", 15, FontWeight.SemiBold),
                    Caption("Add a subscription, or paste a config (vless://, vmess://, trojan://, ss://, hysteria2://, tuic://, a sing-box / Xray / Clash file)."),
                },
            }));
            return;
        }

        var st = S.Orchestrator.Status;
        var selected = S.Settings.Current.Connection.SelectedProfileId;
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16, RowSpacing = 16 };
        _list.Children.Add(columns);
        var groupIndex = 0;
        foreach (var group in visible.GroupBy(p => p.Origin.SubscriptionId ?? string.Empty))
        {
            var groupPanel = new StackPanel { Spacing = 4 };
            if (groupIndex % 2 == 0) { columns.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); }
            Grid.SetColumn(groupPanel, groupIndex % 2);
            Grid.SetRow(groupPanel, groupIndex / 2);
            columns.Children.Add(groupPanel);
            groupIndex++;
            var (name, official, nex) = group.Key.Length > 0 && _subs.TryGetValue(group.Key, out var sub) ? sub : ("Manual", false, false);
            var collapsed = _collapsed.Contains(group.Key);
            groupPanel.Children.Add(GroupHeader(group.Key, name, official, group.Count(), collapsed));
            var groupId = group.Key;
            var actions = new WrapPanel { Orientation = Orientation.Horizontal };
            if (groupId.Length > 0)
            {
                var update = Ghost(_updatingGroups.Contains(groupId) ? "Updating…" : "Update group", () => _ = RefreshGroupAsync(groupId, name));
                update.IsEnabled = !_updatingGroups.Contains(groupId);
                update.Tag = groupId;
                update.Margin = new Thickness(0, 0, 8, 8);
                Avalonia.Automation.AutomationProperties.SetName(update, "Update group " + name);
                actions.Children.Add(update);
            }
            var ping = Ghost("Ping group", () => _ = TestGroupAsync(groupId));
            ping.IsEnabled = _testCts is null;
            ping.Tag = groupId;
            ping.Margin = new Thickness(0, 0, 0, 8);
            Avalonia.Automation.AutomationProperties.SetName(ping, "Ping group " + name);
            actions.Children.Add(ping);
            groupPanel.Children.Add(actions);
            if (!collapsed)
            {
                foreach (var p in group)
                {
                    groupPanel.Children.Add(ServerRow(p, nex, p.Id == selected, st.State == ConnectionState.Connected && st.ProfileId == p.Id, official));
                }
            }
        }
    }

    private Border GroupHeader(string key, string name, bool official, int count, bool collapsed)
    {
        var chevron = Icon(Icons.Chevron, 16, Text2);
        chevron.RenderTransform = new RotateTransform(collapsed ? -90 : 0);
        var title = new TextBlock { Text = name, FontWeight = FontWeight.SemiBold, Foreground = B(Text2), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 10 };
        grid.Children.Add(chevron);
        Grid.SetColumn(title, 1);
        grid.Children.Add(title);
        if (official)
        {
            var badge = Badge("✓ Official", Accent);
            Grid.SetColumn(badge, 2);
            grid.Children.Add(badge);
        }

        var countText = Hint($"{count}");
        countText.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(countText, 3);
        grid.Children.Add(countText);
        var header = new Border { Padding = new Thickness(6, 14, 8, 6), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand), Child = grid };
        header.PointerPressed += (_, _) =>
        {
            if (!_collapsed.Remove(key))
            {
                _collapsed.Add(key);
            }

            Render();
        };
        return header;
    }

    internal Border ServerRow(ProxyProfile p, bool nex, bool isDefault, bool active, bool official)
    {
        var h = S.Health.Snapshot(p.Id);
        var testing = _testingIds.Contains(p.Id);
        var latency = h.Label switch
        {
            HealthLabel.Unknown => testing ? "Testing…" : "—",
            HealthLabel.Failed => "Failed",
            _ => h.MedianLatencyMs is { } ms ? $"{ms:0} ms" : "OK",
        };
        var latencyColor = h.Label switch
        {
            HealthLabel.Unknown => Text2,
            HealthLabel.Failed => Look.P.IsLight ? Color.Parse("#B91C1C") : Danger,
            _ when h.MedianLatencyMs is < 800 => Look.P.IsLight ? Color.Parse("#15803D") : Success,
            _ when h.MedianLatencyMs is < 1800 => Look.P.IsLight ? Color.Parse("#92400E") : Warning,
            _ => Color.Parse(Look.P.IsLight ? "#C2410C" : "#F97316"),
        };

        var badges = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        void Mark(string symbol, string meaning, Color color)
        {
            var mark = T(symbol, 10, FontWeight.SemiBold, color);
            ToolTip.SetTip(mark, meaning);
            Avalonia.Automation.AutomationProperties.SetName(mark, meaning);
            badges.Children.Add(mark);
        }
        if (nex)
        {
            Mark("Nex", "Nex subscription", Text2);
        }
        if (official) { Mark("✓", "Official subscription", Accent); }

        if (active)
        {
            Mark("●", "Active server", Success);
        }

        if (isDefault)
        {
            Mark("◆", "Default server", Accent);
        }

        if (ConfigTraits.IsRelay(p))
        {
            Mark("↗", "Relay", Accent2);
        }

        if (h.Label is HealthLabel.Excellent && h.MedianLatencyMs is < 400)
        {
            Mark("⚡", "Measured fast in the last test", Success);
        }

        if (p.SyncState == ProfileSyncState.RemovedByProvider)
        {
            Mark("×", "Removed by provider", Danger);
        }
        else if (p.SyncState == ProfileSyncState.New) { Mark("+", "New server", Accent); }

        var name = new TextBlock { Name = "ServerName", Text = p.DisplayName, FontSize = 12, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap };
        ToolTip.SetTip(name, p.DisplayName);
        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 5 };
        if (p.User.IsFavorite)
        {
            nameRow.Children.Add(Icon(Icons.Star, 14, Warning));
        }

        Grid.SetColumn(name, 1);
        nameRow.Children.Add(name);
        Grid.SetColumn(badges, 2);
        nameRow.Children.Add(badges);

        var details = new TextBlock { Name = "ServerDetails", Text = $"{p.Protocol} · {p.Transport.Type}" + (p.Tls.IsReality ? " · REALITY" : p.Tls.Enabled ? " · TLS" : string.Empty), FontSize = 10, Foreground = B(Text2), TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(details, details.Text);
        var latencyText = new TextBlock { Name = "ServerLatency", Text = latency, FontSize = 10, Foreground = B(latencyColor), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Left };
        ToolTip.SetTip(latencyText, h.Label.ToString());
        var detailsRow = new Grid { ColumnDefinitions = new ColumnDefinitions("76,*"), ColumnSpacing = 4 };
        detailsRow.Children.Add(latencyText); Grid.SetColumn(details, 1); detailsRow.Children.Add(details);
        var info = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { nameRow, detailsRow },
        };
        var connect = active ? Ghost("Disconnect", () => _ = Guard(() => S.Orchestrator.DisconnectAsync())) : Primary("Connect", () => _ = ConnectAsync(p));
        connect.Name = "ServerConnect"; connect.FontSize = 11; connect.Padding = new Thickness(8, 4); connect.MinHeight = 30;
        var more = new Button { Content = Icon(Icons.More, 14, Text2, 3), Background = Brushes.Transparent, Padding = new Thickness(4), ContextMenu = Menu(p, isDefault) };
        Avalonia.Automation.AutomationProperties.SetName(more, "More actions for " + p.DisplayName);
        more.Click += (_, _) => more.ContextMenu?.Open(more);

        // Round flag of the exit IBOX last saw for this server (initials badge until it has connected once).
        var flag = new FlagView { Width = 28, Height = 28, CountryCode = S.Insights.Get(p.Fingerprint)?.Exit?.CountryCode ?? Domain.Visuals.CountryGuess.FromName(p.DisplayName), VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        grid.Children.Add(flag);
        Grid.SetColumn(info, 1);
        grid.Children.Add(info);
        Grid.SetColumn(connect, 2);
        grid.Children.Add(connect);
        Grid.SetColumn(more, 3);
        grid.Children.Add(more);

        IBrush Rest() => active ? B(Success, Look.P.IsLight ? 0.07 : 0.1) : isDefault ? B(Accent, Look.P.IsLight ? 0.06 : 0.09) : CardFill;
        // Rows are flat (a border, no blurred shadow): a long list scrolls without redrawing a shadow per row.
        var row = new Border
        {
            Name = "ServerRow", Tag = p.Id,
            Background = Rest(),
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(10, 8),
            Margin = new Thickness(0, 0, 0, 4),
            Child = grid,
            ContextMenu = Menu(p, isDefault),
        };
        row.PointerEntered += (_, _) => row.Background = B(CardHover);
        row.PointerExited += (_, _) => row.Background = Rest();
        row.DoubleTapped += (_, _) => _ = ConnectAsync(p);
        return row;
    }

    private ContextMenu Menu(ProxyProfile p, bool isDefault)
    {
        MenuItem Item(string header, Func<Task> action)
        {
            var m = new MenuItem { Header = header };
            m.Click += (_, _) => _ = Guard(action);
            return m;
        }

        return new ContextMenu
        {
            ItemsSource = new Control[]
            {
                Item("Connect", () => ConnectAsync(p)),
                Item(isDefault ? "Default server ✓" : "Set as default", () =>
                {
                    S.Settings.Update(x => x with { Connection = x.Connection with { SelectedProfileId = p.Id, SmartMode = false } });
                    Render();
                    return Task.CompletedTask;
                }),
                Item("Test", async () =>
                {
                    await S.Health.TestAsync([p], new ProbeRequestOptions { Force = true }, Shell.Lifetime.Token);
                    Render();
                }),
                Item(p.User.IsFavorite ? "Remove from favorites" : "Favorite", async () =>
                {
                    await S.ProfileService.SetFavoriteAsync(p.Id, !p.User.IsFavorite, Shell.Lifetime.Token);
                    await LoadAsync();
                }),
                new Separator(),
                Item("Rename…", async () =>
                {
                    if (await Shell.PromptAsync("Rename", "Name shown for this server:", p.DisplayName) is { Length: > 0 } n)
                    {
                        await S.ProfileService.RenameAsync(p.Id, n.Trim(), Shell.Lifetime.Token);
                        await LoadAsync();
                    }
                }),
                Item("Duplicate", async () =>
                {
                    await S.ProfileService.DuplicateAsync(p.Id, Shell.Lifetime.Token);
                    await LoadAsync();
                }),
                Item("Delete", async () =>
                {
                    if (await Shell.ConfirmAsync("Delete server", $"Delete \"{p.DisplayName}\"? Servers from a subscription come back on its next update.", "Delete"))
                    {
                        await S.ProfileService.DeleteAsync(p.Id, Shell.Lifetime.Token);
                        await LoadAsync();
                    }
                }),
            },
        };
    }

    private Task ConnectAsync(ProxyProfile p) => Guard(async () =>
    {
        S.Settings.Update(x => x with { Connection = x.Connection with { SelectedProfileId = p.Id, SmartMode = false } });
        if (S.Orchestrator.Status.State == ConnectionState.Connected)
        {
            await S.Orchestrator.SwitchToAsync(p.Id, Shell.Lifetime.Token);
        }
        else if (ConnectionStateRules.IsIdle(S.Orchestrator.State))
        {
            Shell.Navigate(Shell.Dashboard);
            await S.PrepareTunAsync(Shell.Lifetime.Token);
            await S.Orchestrator.ConnectAsync(new ConnectRequest { ProfileId = p.Id, Smart = false }, Shell.Lifetime.Token);
        }
    });

    private async Task RefreshGroupAsync(string id, string name)
    {
        if (!_updatingGroups.Add(id)) { return; }
        Render();
        try
        {
            var report = await S.SubscriptionService.RefreshAsync(id, Shell.Lifetime.Token);
            Shell.Toast(name, report.Succeeded
                ? $"Updated: {report.Added} new, {report.Changed} changed, {report.Removed} removed."
                : "Update failed — " + Security.SecretRedactor.Redact(report.Error ?? "Unknown error") + ". Existing servers were kept.", warning: !report.Succeeded);
            await LoadAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Shell.Toast(name, Security.SecretRedactor.Redact(ex.Message), warning: true);
        }
        finally { _updatingGroups.Remove(id); Render(); }
    }

    private Task TestGroupAsync(string id) => _testCts is null
        ? TestAsync(_all.Where(p => (p.Origin.SubscriptionId ?? string.Empty) == id).ToList())
        : Task.CompletedTask;

    private async Task TestVisibleAsync()
    {
        if (_testCts is not null)
        {
            await _testCts.CancelAsync();
            return;
        }

        await TestAsync(Visible());
    }

    private async Task TestAsync(List<ProxyProfile> visible)
    {
        if (visible.Count == 0)
        {
            return;
        }

        _testCts = CancellationTokenSource.CreateLinkedTokenSource(Shell.Lifetime.Token);
        _testingIds.UnionWith(visible.Select(p => p.Id));
        _testButton!.Content = "Cancel";
        _testOrb.IsVisible = true;
        Render();
        try
        {
            await Task.Run(() => _probeServers(visible, _testCts.Token));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Shell.Toast("Test failed", Security.SecretRedactor.Redact(ex.Message), warning: true);
        }
        finally
        {
            _testCts.Dispose();
            _testCts = null;
            _testingIds.Clear();
            _testButton.Content = "Test visible";
            _testOrb.IsVisible = false;
            Render();
        }
    }

    private Task ImportClipboardAsync() => Guard(async () =>
    {
        var text = TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null;
        if (string.IsNullOrWhiteSpace(text))
        {
            text = await Shell.PromptAsync("Import", "Paste config links (one per line) or a subscription link:", null);
        }

        await ImportTextAsync(text);
    });

    public async Task ImportTextAsync(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (text.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !text.Contains('\n', StringComparison.Ordinal))
        {
            var sub = await S.SubscriptionService.AddAsync(text, null, null, Shell.Lifetime.Token);
            var report = await S.SubscriptionService.RefreshAsync(sub.Id, Shell.Lifetime.Token);
            Shell.Toast("Subscription added", $"{sub.Name}: {report.Added} servers.");
        }
        else
        {
            var r = await S.ProfileService.ImportTextAsync(text, Shell.Lifetime.Token);
            Shell.Toast(r.Imported.Count > 0 ? "Imported" : "Nothing imported", r.Imported.Count > 0 ? $"{r.Imported.Count} servers added." : "No supported config found in the text.", warning: r.Imported.Count == 0);
        }

        await LoadAsync();
    }

    private Task ImportFileAsync() => Guard(async () =>
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Import configs", AllowMultiple = false });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            var r = await S.ProfileService.ImportFileAsync(path, Shell.Lifetime.Token);
            Shell.Toast("Imported", $"{r.Imported.Count} servers added.");
            await LoadAsync();
        }
    });

    private static Control Right(Control c)
    {
        DockPanel.SetDock(c, Dock.Right);
        c.VerticalAlignment = VerticalAlignment.Center;
        return c;
    }
}
