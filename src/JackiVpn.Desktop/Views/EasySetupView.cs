using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Linq;
using JackiVpn.Domain.Visuals;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using JackiVpn.Desktop.Composition;
using JackiVpn.Desktop.ViewModels;
using JackiVpn.Security;

namespace JackiVpn.Desktop.Views;

internal sealed class EasySetupView : Grid
{
    private readonly AppServices _services;
    private readonly MainViewModel _main;
    private readonly TextBlock _step = new() { Margin = new Thickness(0,0,0,16) };
    private readonly StackPanel _body = new();
    private readonly PrismGlow _glow=new();
    private readonly UniformGrid _actions = new() { Columns = 3, Margin = new Thickness(-6,10,-6,0) };
    private readonly SetupGlyph _hero = new() { Width = 76, Height = 76, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0,0,0,26) };
    private SetupSymbol _symbol = SetupSymbol.Telegram;
    private bool _busy;
    private bool _finishing;
    private bool Reduced => _services.Settings.Current.Ui.ReduceMotion || !SystemParameters.ClientAreaAnimation;
    private readonly StackPanel _stage = new() { MaxWidth = 960, Margin = new Thickness(24), VerticalAlignment = VerticalAlignment.Center };

    private EasySetupView(AppServices services, MainViewModel main)
    {
        _services = services; _main = main;
        SetResourceReference(BackgroundProperty, "B.WindowFill");
        _hero.Reduced = services.Settings.Current.Ui.ReduceMotion;
        _glow.Reduced=Reduced;Children.Add(_glow);
        MouseMove+=(_,e)=> { _glow.FocalPoint=Math.Clamp(e.GetPosition(this).X/Math.Max(1,ActualWidth),0,1);_glow.InvalidateVisual(); };
        _stage.Children.Add(_hero);
        _actions.SizeChanged += (_,_) => { foreach (Button tile in _actions.Children) { tile.Width = tile.Height = Math.Max(72, Math.Min(156, _actions.ActualWidth / 3 - 12)); } };
        Children.Add(new Viewbox { Child = _stage, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        _step.SetResourceReference(TextBlock.ForegroundProperty, "B.TextSecondary");
        _stage.Children.Add(_step); _stage.Children.Add(_body);
        if (services.Ibox.SignedIn) { _ = ImportAccountAsync(); }
        else { Account(); }
    }

    public static void Show(AppServices services, MainViewModel main)
    {
        var view = new EasySetupView(services, main);
        MainWindow.Current?.ShowSetup(view);
    }

    private async Task FinishAsync(bool choose = false)
    {
        if (_finishing) { return; }
        _glow.Visibility=Visibility.Collapsed;
        _finishing = true;
        _body.Children.Clear(); _step.Text = "IBOX";
        _stage.Children[0].Visibility = Visibility.Collapsed;
        foreach (var footer in _stage.Children.OfType<Button>()) { footer.Visibility = Visibility.Collapsed; }
        _step.Foreground = Brushes.LightGray;
        _step.HorizontalAlignment = HorizontalAlignment.Center;
        Background = new SolidColorBrush(Color.FromRgb(12, 13, 16));
        var welcome = new TextBlock { Text = "Welcome", FontSize = 64, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0,20,0,22) };
        AddBody(welcome);
        if (!Reduced)
        {
            welcome.BeginAnimation(OpacityProperty, new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(1900)));
            var blur = new BlurEffect { Radius = 18 }; welcome.Effect = blur;
            blur.BeginAnimation(BlurEffect.RadiusProperty, new DoubleAnimation(18,0,TimeSpan.FromMilliseconds(2300)));
        }
        try
        {
            await Task.Delay(5300, _services.Lifetime);
            var status = Hint("Applying your settings…"); status.Foreground = Brushes.LightGray; status.HorizontalAlignment = HorizontalAlignment.Center; _body.Children.Add(status);
            await ReloadAsync();
            _services.Settings.Update(s => s with { Ui = s.Ui with { TourSeen = true } });
            _services.Ibox.MarkSignInOffered();
            await Task.Delay(1000, _services.Lifetime);
            _main.Navigate(choose ? _main.Servers : _main.Dashboard);
            await MainWindow.Current!.FinishSetupAsync(this);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OutOfMemoryException) { _finishing = false; Sources("Could not finish setup. " + SecretRedactor.Redact(ex.Message)); }
    }

    private void Page(int step, string title, string detail)
    {
        _glow.Reduced=Reduced;
        SetResourceReference(BackgroundProperty, "B.WindowFill");
        _stage.Children[0].Visibility = Visibility.Visible;
        _step.SetResourceReference(TextBlock.ForegroundProperty, "B.TextSecondary");
        _step.HorizontalAlignment = HorizontalAlignment.Left;
        _body.IsEnabled = true;
        if (!Reduced) { _body.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280))); }
        _step.Text = $"{step} / 3   ·   Account → Servers → Ready";
        _body.Children.Clear(); _actions.Children.Clear();
        _symbol = step == 1 ? SetupSymbol.Telegram : step == 2 ? SetupSymbol.Link : SetupSymbol.Check; _hero.Morph(_symbol);
        AddBody(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        AddBody(Hint(detail));
        _body.Children.Add(_actions);
    }
    private void Account()
    {
        Page(1, "Get connected in a few steps", "Sign in with Telegram to bring in the subscriptions on your IBOX account, or continue with your own links. You can sign in later.");
        var login = Button("Sign in with Telegram", () =>
        {
            Page(1, "Connect your Telegram account", "Approve the sign-in in Telegram. IBOX will continue here automatically.");
            var form = AccountWindow.SignIn(_services.Ibox.Account.Login, "Your subscriptions will be added after sign-in.", result =>
            {
                _services.Ibox.SignIn(result);
                _ = ImportAccountAsync();
            }, null, autoStart: true);
            AddBody(form);
            AddBody(Button("Continue without Telegram", () => Sources(), primary: false));
        });
        AddBody(login);
        if (!_stage.Children.OfType<Button>().Any())
        {
            var advanced = new Button { Content = "Advanced setup · appearance & language", Margin = new Thickness(0,14,0,0) };
            advanced.Click += (_,_) => Advanced(); _stage.Children.Add(advanced);
        }
        AddBody(Button("Continue without Telegram", () => Sources(), primary: false));
        AddBody(Button("Set up later", async () => await FinishAsync(), primary: false));
    }

    private void Advanced()
    {
        Page(1,"Make IBOX yours","Appearance and language can always be changed in Settings.");
        _body.Children.Remove(_actions);
        System.Windows.Controls.Primitives.UniformGrid Section(string title)
        {
            var heading=new TextBlock { Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(6,12,6,4) };heading.SetResourceReference(TextBlock.ForegroundProperty,"B.Text");_body.Children.Add(heading);
            var choices=new System.Windows.Controls.Primitives.UniformGrid { Columns=3 };_body.Children.Add(choices);return choices;
        }
        void Selected(Button button,bool selected)
        {
            button.BorderThickness=new Thickness(selected?2:0);button.SetResourceReference(Control.BorderBrushProperty,"B.Accent");
            if(selected) { button.SetResourceReference(Control.BackgroundProperty,"B.AccentSoft"); }
        }
        var themes=Section("Appearance");
        foreach(var (name,theme) in new[] { ("Dark",Domain.Settings.AppTheme.Dark),("Light",Domain.Settings.AppTheme.Light),("Follow system",Domain.Settings.AppTheme.System) })
        {
            var choice=Button(name,()=> { _services.Settings.Update(s=>s with { Ui=s.Ui with { Theme=theme } });Advanced(); },false);
            Selected(choice,_services.Settings.Current.Ui.Theme==theme || theme==Domain.Settings.AppTheme.Dark && _services.Settings.Current.Ui.Theme is Domain.Settings.AppTheme.Black or Domain.Settings.AppTheme.Blue or Domain.Settings.AppTheme.Gray);themes.Children.Add(choice);
        }
        var languages=Section("Language");
        foreach(var (name,language) in new[] { ("فارسی","fa"),("English","en"),("System language","auto") })
        {
            var choice=Button(name,()=> { _services.Settings.Update(s=>s with { Ui=s.Ui with { Language=language } });Advanced(); },false);
            Selected(choice,_services.Settings.Current.Ui.Language==language);languages.Children.Add(choice);
        }
        var reduce=new CheckBox { Content="Reduce motion",IsChecked=Reduced,Margin=new Thickness(6,12,0,12) };
        reduce.Click+=(_,_)=> { _services.Settings.Update(s=>s with { Ui=s.Ui with { ReduceMotion=reduce.IsChecked==true } });_hero.Reduced=Reduced; };
        _body.Children.Add(reduce);var next=new Button { Content="Continue",Margin=new Thickness(6),MinHeight=44 };next.Click+=(_,_)=>Account();_body.Children.Add(next);
    }

    private async Task ImportAccountAsync()
    {
        if (_busy) { return; }
        _busy = true;
        Page(2, "Adding your subscriptions", "Reading the subscriptions from your IBOX account…");
        try
        {
            await _services.AccountImport.ImportAsync(null, _services.Lifetime);
            var count = await ReloadAsync();
            if (count > 0) { Ready(count, "Your account's subscriptions are available in IBOX."); }
            else { Sources("No servers were returned by this account yet. You can add a link or sync another device."); }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Sources("Could not read your subscriptions. " + SecretRedactor.Redact(ex.Message));
        }
        finally { _busy = false; }
    }

    private void Sources(string? note = null)
    {
        Page(2, "Add your servers", note ?? "Paste a subscription link or a config link (VLESS, VMess, Trojan and other supported formats). Or bring your servers from another device.");
        var link = new TextBox { AcceptsReturn = true, Height = 120, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0,12,0,0), Tag = "Subscription URL or config links" };
        System.Windows.Automation.AutomationProperties.SetName(link, "Subscription or config links");
        AddBody(link);
        var status = Hint("");
        var add = Button("Add and continue", () => { });
        add.Click += async (_, _) =>
        {
            if (_busy) { return; }
            var text = link.Text.Trim();
            if (text.Length == 0) { status.Text = "Paste a subscription or config link first."; link.Focus(); return; }
            _busy = true; add.IsEnabled = link.IsEnabled = false; status.Text = "Adding servers…";
            try
            {
                if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http")
                {
                    var sub = await _services.SubscriptionService.AddAsync(text, null, null, _services.Lifetime);
                    if (sub.ProfileCount == 0) { status.Text = sub.LastError ?? "This subscription returned no servers. Check the link and try again."; return; }
                }
                else
                {
                    var imported = await _services.ProfileService.ImportTextAsync(text, _services.Lifetime);
                    if (imported.Imported.Count == 0) { status.Text = "No new configs were found. Check the link, or choose existing servers below."; return; }
                }
                var count = await ReloadAsync();
                Ready(count, "Your servers were added successfully.");
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { status.Text = SecretRedactor.Redact(ex.Message); }
            finally { _busy = false; add.IsEnabled = link.IsEnabled = true; }
        };
        AddBody(add); _body.Children.Add(status);
        AddBody(Button("Sync with another device", async () =>
        {
            if (_busy) { return; }
            EcosystemView.ShowDialog(_main.Ecosystem);
            var count = await ReloadAsync();
            if (count > 0) { Ready(count, "Your servers are ready after device sync."); }
            else { status.Text = "No servers received yet. Pair with your other device to continue."; }
        }, primary: false));
        AddBody(Button("Use existing servers", async () =>
        {
            var count = await ReloadAsync();
            if (count > 0) { Ready(count, "Your saved servers are ready."); }
            else { status.Text = "There are no saved servers yet."; }
        }, primary: false));
        if (!_services.Ibox.SignedIn) { AddBody(Button("Back to Telegram sign-in", Account, primary: false)); }
        AddBody(Button("Set up later", async () => await FinishAsync(), primary: false));
    }

    private async Task<int> ReloadAsync()
    {
        await _main.Servers.LoadAsync();
        await _main.Subscriptions.LoadAsync();
        return (await _services.Profiles.GetAllAsync(_services.Lifetime)).Count;
    }
    private void Ready(int count, string detail)
    {
        Page(3, $"{count} servers ready", detail + " Choose a server yourself, or enable Smart Connect so IBOX picks one when you connect.");
        _main.ShowToast("Setup", $"{count} servers available. Choose a server or enable Smart Connect.");
        AddBody(Button("Use Smart Connect", () =>
        {
            _main.Dashboard.SmartMode = true;
            _ = FinishAsync();
            _main.ShowToast("Smart Connect ready", "IBOX will pick a working server when you connect.");
        }));
        AddBody(Button("Choose a server", async () => await FinishAsync(choose: true), primary: false));
        AddBody(Button("Add another link", () => Sources(), primary: false));
    }
    private void AddBody(UIElement element)
    {
        if (element is Button button) { _actions.Children.Add(button); return; }
        if (element is StackPanel panel) { ExtractButtons(panel); }
        var position = _body.Children.IndexOf(_actions);
        _body.Children.Insert(position < 0 ? _body.Children.Count : position, element);
    }
    private void ExtractButtons(Panel panel)
    {
        foreach (var child in panel.Children.Cast<UIElement>().ToArray())
        {
            if (child is Button button) { var label = button.Content?.ToString() ?? "Continue"; panel.Children.Remove(button); StyleTile(button,label); _actions.Children.Add(button); }
            else if (child is Panel nested) { ExtractButtons(nested); }
        }
    }
    private void StyleTile(Button button, string label)
    {
        var symbol = SetupSymbols.ForLabel(label);
        var glyph = new SetupGlyph { Width=34, Height=34, Reduced=_services.Settings.Current.Ui.ReduceMotion, HorizontalAlignment=HorizontalAlignment.Center, Margin=new Thickness(0,0,0,12) };
        var words = new TextBlock { Text=SetupSymbols.CompactLabel(label), FontSize=13, TextWrapping=TextWrapping.Wrap, TextAlignment=TextAlignment.Center, MaxWidth=124 };
        button.Content = new StackPanel { VerticalAlignment=VerticalAlignment.Center, Children = { glyph, words } };
        button.Width=button.Height=156; button.Margin=new Thickness(6); button.Padding=new Thickness(12); button.HorizontalAlignment=HorizontalAlignment.Center;
        button.SetResourceReference(StyleProperty,"Button.Outline"); button.SetResourceReference(Control.BackgroundProperty,"B.Card"); button.SetResourceReference(Control.ForegroundProperty,"B.Text");
        if (label == "Sign in with Telegram")
        {
            button.Resources["B.Text"] = Brushes.White; button.Background = new SolidColorBrush(Color.FromRgb(32,65,100)); words.Foreground = Brushes.White;
            ((StackPanel)button.Content).Children.Add(new TextBlock { Text = "Recommended", Foreground = Brushes.LightSkyBlue, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0,6,0,0) });
        }
        ButtonIcons.SetEnabled(button,false);
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        button.Loaded += (_,_) => glyph.Morph(symbol);
        button.MouseEnter += (_,_) => { glyph.Morph(symbol); _hero.Morph(symbol); };
        button.MouseLeave += (_,_) => _hero.Morph(_symbol);
        button.GotKeyboardFocus += (_,_) => { glyph.Morph(symbol); _hero.Morph(symbol); };
    }
    private static TextBlock Hint(string text)
    {
        var hint = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,10,0,12), LineHeight = 21 };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "B.TextSecondary");
        return hint;
    }
    private Button Button(string label, Action action, bool primary = true)
    {
        var button = new Button();
        StyleTile(button, label);

        button.Click += (_, _) => action();
        return button;
    }
}
