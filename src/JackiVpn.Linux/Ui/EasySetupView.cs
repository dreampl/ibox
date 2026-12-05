using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using JackiVpn.Domain.Visuals;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using static JackiVpn.Linux.Ui.Ui;

namespace JackiVpn.Linux.Ui;

internal sealed class EasySetupView : Border
{
    private readonly Shell _shell;
    private readonly PrismGlow _glow=new();
    private readonly Viewbox _viewport=new();
    private readonly StackPanel _body = new() { Spacing = 12 };
    private readonly TextBlock _step = T("IBOX · ACCOUNT / SERVERS / READY", 12, color: Text2);
    private readonly TaskCompletionSource _done = new();
    private readonly UniformGrid _actions = new() { Columns=3, Margin=new Thickness(-6,8,-6,0) };
    private readonly SetupGlyph _hero = new() { Width=76,Height=76,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,24) };
    private SetupSymbol _symbol=SetupSymbol.Telegram;
    private bool _busy, _finishing, _advanced;
    internal void RefreshAppearance()
    {
        if (_viewport.Child is StackPanel stage)
        {
            foreach (var button in stage.Children.OfType<Button>())
            {
                button.Background = B(TileBg); button.Foreground = B(Text); button.BorderBrush = B(Ui.Border);
            }
        }
        if (_advanced) { Advanced(); } else { Background = B(Ui.Window); }
    }
    private bool Reduced => _shell.Services.Settings.Current.Ui.ReduceMotion;

    public EasySetupView(Shell shell)
    {
        _shell = shell;
        shell.Lifetime.Token.Register(() => _done.TrySetCanceled(shell.Lifetime.Token));
        Background = B(Ui.Window);
        _hero.Reduced = Reduced;
        _actions.SizeChanged += (_,_) => { foreach(var tile in _actions.Children.OfType<Button>()) { tile.Width=tile.Height=Math.Max(72,Math.Min(156,_actions.Bounds.Width/3-12)); } };
        _viewport.Stretch=Stretch.Uniform;_viewport.StretchDirection=StretchDirection.DownOnly;
        _viewport.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = new StackPanel { Width = 880, Margin = new Thickness(28), VerticalAlignment = VerticalAlignment.Center, Spacing = 18, Children = { _hero, _step, _body } } };
        _glow.Reduced=Reduced;Child=new Grid { Children={_glow,_viewport} };
        if(_viewport.Child is Viewbox nested) { var stageContent=nested.Child; nested.Child=null;_viewport.Child=stageContent; }
        PointerMoved+=(_,e)=> { _glow.FocalPoint=Math.Clamp(e.GetPosition(this).X/Math.Max(1,Bounds.Width),0,1);_glow.InvalidateVisual(); };
        if (!Reduced) { _body.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(240) }]; }
        if (shell.Services.Ibox.SignedIn) { _ = Import(); } else { Account(); }
        if (_viewport.Child is StackPanel stage)
        {
            var advanced = Ghost("Advanced setup · appearance & language", Advanced);advanced.HorizontalAlignment=HorizontalAlignment.Stretch;advanced.Margin=new Thickness(0,14,0,0); stage.Children.Add(advanced);
        }
    }
    public Task Completion => _done.Task;
    private void Page(string title, string detail)
    {
        _glow.Reduced=Reduced;
        _advanced=false;
        Background = B(Ui.Window); _step.Foreground = B(Text2); _step.HorizontalAlignment = HorizontalAlignment.Left;
        if (_viewport.Child is StackPanel stage) { stage.Children[0].IsVisible = true; }
        _body.Opacity = 0; _body.Children.Clear(); _actions.Children.Clear();
        var heading = T(title, 24, FontWeight.SemiBold); heading.TextWrapping = TextWrapping.Wrap;
        var text = T(detail, 14, color: Text2); text.TextWrapping = TextWrapping.Wrap;
        AddBody(heading); AddBody(text);
        _body.Children.Add(_actions);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _body.Opacity = 1);
    }
    private void AddBody(Control element)
    {
        if(element is Button button) { _actions.Children.Add(button); return; }
        if(element is StackPanel panel) { ExtractButtons(panel); }
        var index=_body.Children.IndexOf(_actions); _body.Children.Insert(index<0?_body.Children.Count:index,element);
    }
    private void ExtractButtons(Panel panel)
    {
        foreach(var child in panel.Children.ToArray())
        {
            if(child is Button button) { var text=button.Content?.ToString()??"Continue"; panel.Children.Remove(button); StyleTile(button,text); _actions.Children.Add(button); }
            else if(child is Panel nested) { ExtractButtons(nested); }
        }
    }
    private void StyleTile(Button button,string label)
    {
        var symbol=SetupSymbols.ForLabel(label);
        var glyph=new SetupGlyph { Width=34,Height=34,Reduced=Reduced,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,12) };
        var words=T(SetupSymbols.CompactLabel(label),13); words.TextWrapping=TextWrapping.Wrap; words.TextAlignment=TextAlignment.Center; words.MaxWidth=124;
        button.Content=new StackPanel { VerticalAlignment=VerticalAlignment.Center,Children={glyph,words} };
        button.Width=button.Height=156; button.Margin=new Thickness(6); button.Padding=new Thickness(12); button.CornerRadius=new CornerRadius(20);
        button.Background=B(CardBg); button.Foreground=B(Text);
        if (label == "Sign in with Telegram") { button.Background=B(Color.Parse(Look.P.IsLight?"#D8EBFF":"#204164")); words.Foreground=B(Text); ((StackPanel)button.Content).Children.Add(T("Recommended",11,color:Look.P.IsLight?Color.Parse("#245580"):Color.Parse("#91CAFF"))); } button.HorizontalAlignment=HorizontalAlignment.Center;
        Avalonia.Automation.AutomationProperties.SetName(button,label);
        button.AttachedToVisualTree += (_,_) => glyph.Morph(symbol);
        button.PointerEntered += (_,_) => { glyph.Morph(symbol); _hero.Morph(symbol); };
        button.PointerExited += (_,_) => _hero.Morph(_symbol);
        button.GotFocus += (_,_) => { glyph.Morph(symbol); _hero.Morph(symbol); };
    }
    private Button Action(string text, Func<Task> action, bool primary = false)
    {
        var button = new Button(); StyleTile(button,text);
        button.Click += async (_, _) =>
        {
            if (_busy || _finishing) { return; }
            _busy = true; button.IsEnabled = false;
            try { await action(); }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is not OutOfMemoryException) { var finishing = _finishing; _finishing = false; if (finishing) { Sources(); } var error = T(Security.SecretRedactor.Redact(ex.Message), 13, color: Danger); error.TextWrapping = TextWrapping.Wrap; AddBody(error); }
            finally { _busy = false; button.IsEnabled = true; }
        };
        return button;
    }
    private void Account()
    {
        _symbol=SetupSymbol.Telegram; _hero.Morph(_symbol);
        Page("Your connection starts here", "Sign in with Telegram to bring your subscriptions, or use your own link. You can change this later.");
        AddBody(Action(_shell.Services.Ibox.SignedIn ? "Use my IBOX account" : "Sign in with Telegram", async () =>
        {
            if (_shell.Services.Ibox.SignedIn) { await Import(); return; }
            Page("Connect your Telegram account", "Approve in Telegram, then return to IBOX.");
            AddBody(AccountWindow.SignIn(_shell.Services.Ibox.Account.Login, "Your subscriptions follow your account.", result => { _shell.Services.Ibox.SignIn(result); _ = Import(); }, null, autoStart: true));
            AddBody(Action("Continue without Telegram", () => { Sources(); return Task.CompletedTask; }));
        }, true));
        AddBody(Action("Continue without Telegram", () => { Sources(); return Task.CompletedTask; }));
        AddBody(Action("Set up later", () => Finish(false)));
    }
    private void Advanced()
    {
        Page("Make IBOX yours", "Appearance and language can always be changed in Settings."); _advanced=true;
        _body.Children.Remove(_actions);
        UniformGrid Section(string title)
        {
            _body.Children.Add(T(title,16,FontWeight.SemiBold));
            var choices=new UniformGrid { Columns=3 };_body.Children.Add(choices);return choices;
        }
        void Selected(Button button,bool selected)
        {
            button.Background=B(selected?TileBg:CardBg);button.BorderBrush=B(Accent);button.BorderThickness=new Thickness(selected?2:0);
        }
        var themes=Section("Appearance");
        foreach(var (label,theme) in new[] { ("Dark",Domain.Settings.AppTheme.Dark),("Light",Domain.Settings.AppTheme.Light),("Follow system",Domain.Settings.AppTheme.System) })
        {
            var button=Action(label,()=> { _shell.Services.Settings.Update(s=>s with { Ui=s.Ui with { Theme=theme } });Advanced();return Task.CompletedTask; });
            Selected(button,_shell.Services.Settings.Current.Ui.Theme==theme || theme==Domain.Settings.AppTheme.Dark && _shell.Services.Settings.Current.Ui.Theme is Domain.Settings.AppTheme.Black or Domain.Settings.AppTheme.Blue or Domain.Settings.AppTheme.Gray);themes.Children.Add(button);
        }
        var languages=Section("Language");
        foreach(var (label,language) in new[] { ("فارسی","fa"),("English","en"),("System language","auto") })
        {
            var button=Action(label,()=> { _shell.Services.Settings.Update(s=>s with { Ui=s.Ui with { Language=language } });Advanced();return Task.CompletedTask; });
            Selected(button,_shell.Services.Settings.Current.Ui.Language==language);languages.Children.Add(button);
        }
        var reduce=new CheckBox { Content="Reduce motion",IsChecked=Reduced };
        reduce.IsCheckedChanged+=(_,_)=> { _shell.Services.Settings.Update(s=>s with { Ui=s.Ui with { ReduceMotion=reduce.IsChecked==true } });_hero.Reduced=Reduced; };
        _body.Children.Add(reduce);_body.Children.Add(Ghost("Continue",Account));
    }
    private async Task Import()
    {
        Page("Adding your subscriptions", "Reading your account…");
        try { await _shell.Services.AccountImport.ImportAsync(null, _shell.Lifetime.Token); await Ready(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Sources(Security.SecretRedactor.Redact(ex.Message)); }
    }
    private void Sources(string? note = null)
    {
        _symbol=SetupSymbol.Link; _hero.Morph(_symbol);
        Page("Add your servers", note ?? "Paste a subscription or config link. You can also sync with another device.");
        var link = new TextBox { PlaceholderText = "Subscription URL or config link", AcceptsReturn = true, MinHeight = 88, MaxHeight = 130, TextWrapping = TextWrapping.Wrap };
        AddBody(link);
        AddBody(Action("Add and continue", async () =>
        {
            var text = link.Text?.Trim() ?? "";
            if (text.Length == 0) { throw new ArgumentException("Paste a link first."); }
            if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            {
                var sub = await _shell.Services.SubscriptionService.AddAsync(text, null, null, _shell.Lifetime.Token);
                if (sub.ProfileCount == 0) { throw new InvalidOperationException(sub.LastError ?? "No servers returned."); }
            }
            else { await _shell.Services.ProfileService.ImportTextAsync(text, _shell.Lifetime.Token); }
            await Ready();
        }, true));
        AddBody(Action("Use existing or synced servers", Ready));
        AddBody(Action("Sync with another device", () => { _shell.ShowDrawer("Sync device", new SyncDeviceView(_shell)); return Task.CompletedTask; }));
        AddBody(Action("Back", () => { Account(); return Task.CompletedTask; }));
        AddBody(Action("Set up later", () => Finish(false)));
    }
    private async Task Ready()
    {
        var count = (await _shell.Services.Profiles.GetAllAsync(_shell.Lifetime.Token)).Count;
        if (count == 0) { Sources("No servers yet. Add a link, or finish syncing then choose existing servers."); return; }
        _symbol=SetupSymbol.Check; _hero.Morph(_symbol);
        Page($"{count} servers ready", "Choose a server yourself, or let Smart Connect pick one when you connect.");
        AddBody(Action("Use Smart Connect", async () => { _shell.Services.Settings.Update(s => s with { Connection = s.Connection with { SmartMode = true } }); await Finish(false); }, true));
        AddBody(Action("Choose a server", () => Finish(true)));
        AddBody(Action("Add another link", () => { Sources(); return Task.CompletedTask; }));
    }
    private async Task Finish(bool choose)
    {
        if (_finishing) { return; } _finishing = true;
        _glow.IsVisible=false;
        Background = B(Color.Parse("#0C0D10")); _body.Children.Clear(); _step.Text = "IBOX";
        _step.Foreground = Brushes.LightGray;
        _step.HorizontalAlignment = HorizontalAlignment.Center;
        if (_viewport.Child is StackPanel stage) { stage.Children[0].IsVisible = false; foreach (var footer in stage.Children.OfType<Button>()) { footer.IsVisible = false; } }
        var welcome = T("Welcome", 64, FontWeight.SemiBold, Colors.White); welcome.HorizontalAlignment = HorizontalAlignment.Center; welcome.Opacity = 0;
        if (!Reduced) { welcome.Effect = new BlurEffect { Radius = 18 }; welcome.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(1900) }]; }
        AddBody(welcome); welcome.Opacity = 1;
        if (!Reduced && welcome.Effect is BlurEffect blur)
        {
            for (var frame = 0; frame <= 70; frame++) { blur.Radius = 18 * Math.Pow(1 - frame / 70d, 3); await Task.Delay(33, _shell.Lifetime.Token); }
        }
        welcome.Effect = null;
        await Task.Delay(3000, _shell.Lifetime.Token);
        AddBody(T("Applying your settings…", 14, color: Colors.White));
        await _shell.Servers.LoadAsync();
        new SetupProgress(_shell.Services.DataDir).Complete();
        _shell.Services.Settings.Update(s => s with { Ui = s.Ui with { TourSeen = true } }); _shell.Services.Ibox.MarkSignInOffered();
        await Task.Delay(1000, _shell.Lifetime.Token);
        _shell.Navigate(choose ? _shell.Servers : _shell.Dashboard);
        await _shell.FinishSetupAsync(this);
        _done.TrySetResult();
    }
}
