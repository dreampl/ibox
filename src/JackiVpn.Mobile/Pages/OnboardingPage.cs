using JackiVpn.Mobile.Controls;
using JackiVpn.Domain.Visuals;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Pages;

public sealed class OnboardingPage : ContentPage
{
    private readonly MobileServices _s;
    private readonly VerticalStackLayout _body = new() { Spacing = 12 };
    private readonly Label _step = new() { FontSize = 12, Text = "IBOX · ACCOUNT / SERVERS / READY" };
    private readonly IboxAccountPage _loginForm;
    private readonly Grid _actions = new() { ColumnDefinitions={new(GridLength.Star),new(GridLength.Star),new(GridLength.Star)},ColumnSpacing=8,RowSpacing=8 };
    private readonly SetupGlyph _hero = new() { WidthRequest=76,HeightRequest=76,HorizontalOptions=LayoutOptions.Center };
    private int _tileCount;
    private SetupSymbol _symbol=SetupSymbol.Telegram;
    private bool _busy, _finishing;
    private bool Reduced => Motion.Reduced || _s.Settings.Current.Ui.ReduceMotion;
    private static string Tx(string en, string fa) => L.IsPersian ? fa : en;
    public OnboardingPage(MobileServices services)
    {
        _s = services; _loginForm = new IboxAccountPage(services);
        Shell.SetNavBarIsVisible(this, false); FlowDirection = L.Flow;
        BackgroundColor = Rtl.Res("Surface");
        _hero.Reduced=Reduced;
        Content = new Grid { Padding = new Thickness(20,12), Children = { new VerticalStackLayout { Spacing = 12, MaximumWidthRequest = 920, VerticalOptions = LayoutOptions.Center, Children = { _hero, _step, _body } } } };
        Account();
    }
    protected override bool OnBackButtonPressed() { if (!_finishing && !_busy) { Account(); } return true; }
    protected override void OnDisappearing() { _loginForm.CancelSetupLogin(); base.OnDisappearing(); }
    private void Page(string title, string detail)
    {
        BackgroundColor = Rtl.Res("Surface"); _step.TextColor = Rtl.Res("Text2"); _step.HorizontalTextAlignment = TextAlignment.Start;
        _hero.IsVisible = true;
        _loginForm.CancelSetupLogin(); _body.Clear(); _actions.Clear(); _actions.RowDefinitions.Clear(); _tileCount=0;
        AddBody(new Label { Text = title, FontSize = 30, FontFamily = "OpenSansSemibold", TextColor = Rtl.Res("Text") });
        AddBody(new Label { Text = detail, FontSize = 14, TextColor = Rtl.Res("Text2") });
        _body.Add(_actions);
        if (!Reduced) { _body.Opacity = 0; _body.TranslationY = 10; _ = Task.WhenAll(_body.FadeToAsync(1, 280), _body.TranslateToAsync(0, 0, 320, Easing.CubicOut)); }
    }
    private void AddBody(View view)
    {
        if(view is SetupTile tile)
        {
            var row=_tileCount/3; var col=_tileCount%3;
            if(col==0) { _actions.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); }
            _actions.Add(tile,col,row); _tileCount++; return;
        }
        if(view is VerticalStackLayout stack) { ExtractButtons(stack); }
        var index=_body.Children.IndexOf(_actions); _body.Insert(index<0?_body.Children.Count:index,view);
    }
    private void ExtractButtons(Layout layout)
    {
        foreach(var child in layout.Children.ToArray())
        {
            if(child is Button button) { var text=button.Text??"Continue"; layout.Children.Remove(button); AddBody(new SetupTile(button,text,Reduced)); }
            else if(child is Layout nested) { ExtractButtons(nested); }
        }
    }
    private SetupTile Action(string text, Func<Task> action, bool primary = false)
    {
        var button = new Button();
        var tile = new SetupTile(button,text,Reduced);
        button.Pressed += (_,_) => _hero.Morph(SetupSymbols.ForLabel(text));
        button.Clicked += async (_, _) =>
        {
            if (_busy || _finishing) { return; } _busy = true; button.IsEnabled = false;
            try { await action(); }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is not OutOfMemoryException) { var finishing = _finishing; _finishing = false; if (finishing) { Sources(); } AddBody(new Label { Text = Security.SecretRedactor.Redact(ex.Message), TextColor = Rtl.Res("Text2") }); }
            finally { _busy = false; button.IsEnabled = true; }
        };
        return tile;
    }
    private void Account()
    {
        _symbol=SetupSymbol.Telegram; _hero.Morph(_symbol);
        Page(Tx("Your connection starts here", "اتصال تو از اینجا شروع می‌شود"), Tx("Bring your subscriptions with Telegram, or continue with your own link.", "با تلگرام اشتراک‌هایت را بیاور یا با لینک خودت ادامه بده."));
        AddBody(Action(Tx("Sign in with Telegram", "ورود با تلگرام"), async () =>
        {
            if (_s.Ibox.SignedIn) { await Import(); return; }
            Page(Tx("Connect your Telegram account", "حساب تلگرامت را وصل کن"), Tx("Approve in Telegram, then return here.", "ورود را در تلگرام تأیید کن و به اینجا برگرد."));
            AddBody(_loginForm.SignIn(_s.Ibox.Account.Login, "IBOX", result => { _s.Ibox.SignIn(result); _ = Import(); }, null, autoStart: true));
            AddBody(Action(Tx("Continue without Telegram", "ادامه بدون تلگرام"), () => { Sources(); return Task.CompletedTask; }));
        }, true));
        AddBody(Action(Tx("Continue without Telegram", "ادامه بدون تلگرام"), () => { Sources(); return Task.CompletedTask; }));
        AddBody(Action(Tx("Set up later", "بعداً تنظیم می‌کنم"), () => Finish(false)));
        var advanced = new Button { Text = Tx("Advanced setup · appearance & language", "تنظیمات پیشرفته · ظاهر و زبان"), FontSize = 12, BackgroundColor = Colors.Transparent, TextColor = Rtl.Res("Text2") };
        advanced.Clicked += (_,_) => Advanced(); AddBody(advanced);
    }
    private void Advanced()
    {
        Page(Tx("Make IBOX yours", "ایباکس به سلیقهٔ تو"), Tx("These settings stay available in Settings.", "این گزینه‌ها همیشه از تنظیمات برنامه قابل تغییرند."));
        _body.Remove(_actions);
        Grid Section(string heading)
        {
            _body.Add(new Label { Text=heading,FontFamily="OpenSansSemibold",TextColor=Rtl.Res("Text"),FontSize=16 });
            var grid=new Grid { ColumnDefinitions={new(GridLength.Star),new(GridLength.Star),new(GridLength.Star)},ColumnSpacing=8 };
            _body.Add(grid);return grid;
        }
        var themes=Section(Tx("Appearance", "ظاهر برنامه"));var column=0;
        foreach (var (label, theme) in new[] { (Tx("Dark", "تاریک"),Domain.Settings.AppTheme.Dark), (Tx("Light", "روشن"),Domain.Settings.AppTheme.Light), (Tx("System", "سیستم"),Domain.Settings.AppTheme.System) })
        {
            var tile=Action(label,()=> { _s.Settings.Update(s=>s with { Ui=s.Ui with { Theme=theme } });Appearance.Apply(theme);Advanced();return Task.CompletedTask; });
            tile.SetSelected(_s.Settings.Current.Ui.Theme==theme || theme==Domain.Settings.AppTheme.Dark && _s.Settings.Current.Ui.Theme is Domain.Settings.AppTheme.Gray or Domain.Settings.AppTheme.Black or Domain.Settings.AppTheme.Blue);
            themes.Add(tile,column++,0);
        }
        var languages=Section(Tx("Language", "زبان برنامه"));column=0;
        foreach(var (label,code) in new[] { ("فارسی","fa"),("English","en"),(Tx("System language","زبان سیستم"),"auto") })
        {
            var tile=Action(label,()=> { _s.Settings.Update(s=>s with { Ui=s.Ui with { Language=code } });L.Instance.Apply(code);FlowDirection=L.Flow;Advanced();return Task.CompletedTask; });
            tile.SetSelected(_s.Settings.Current.Ui.Language==code);languages.Add(tile,column++,0);
        }
        var motion=new Switch { IsToggled=Reduced };
        motion.Toggled+=(_,e)=> { _s.Settings.Update(s=>s with { Ui=s.Ui with { ReduceMotion=e.Value } });_hero.Reduced=Reduced; };
        _body.Add(new HorizontalStackLayout { Spacing=12,Children={new Label { Text=Tx("Reduce motion","حرکت کمتر"),TextColor=Rtl.Res("Text"),VerticalOptions=LayoutOptions.Center },motion} });
        var next=new Button { Text=Tx("Continue","ادامه") };next.Clicked+=(_,_)=>Account();_body.Add(next);
    }
    private async Task Import()
    {
        Page(Tx("Adding your subscriptions", "در حال افزودن اشتراک‌ها"), Tx("Reading your IBOX account…", "در حال خواندن حساب IBOX…"));
        try { await _s.AccountImport.ImportAsync(null, _s.Lifetime); await Ready(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Sources(Security.SecretRedactor.Redact(ex.Message)); }
    }
    private void Sources(string? note = null)
    {
        _symbol=SetupSymbol.Link; _hero.Morph(_symbol);
        Page(Tx("Add your servers", "سرورهایت را اضافه کن"), note ?? Tx("Paste a subscription or config link, or sync another device.", "لینک اشتراک یا کانفیگ را وارد کن یا از دستگاه دیگر همگام کن."));
        var link = new Editor { Placeholder = Tx("Subscription or config link", "لینک اشتراک یا کانفیگ"), HeightRequest = 100, AutoSize = EditorAutoSizeOption.Disabled }; AddBody(link);
        AddBody(Action(Tx("Add and continue", "افزودن و ادامه"), async () =>
        {
            var text = link.Text?.Trim() ?? ""; if (text.Length == 0) { throw new ArgumentException(Tx("Paste a link first.", "ابتدا لینک را وارد کن.")); }
            if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            {
                var sub = await _s.SubscriptionService.AddAsync(text, null, null, _s.Lifetime);
                if (sub.ProfileCount == 0) { throw new InvalidOperationException(sub.LastError ?? "No servers returned."); }
            }
            else { await _s.ProfileService.ImportTextAsync(text, _s.Lifetime); }
            await Ready();
        }, true));
        AddBody(Action(Tx("Sync with another device", "همگام‌سازی با دستگاه دیگر"), async () =>
        {
            var sync = new EcosystemPage(new ViewModels.EcosystemViewModel(_s));
            var close = new ToolbarItem { Text = Tx("Done", "تمام") }; close.Clicked += async (_, _) => await Navigation.PopModalAsync(); sync.ToolbarItems.Add(close);
            await Navigation.PushModalAsync(new NavigationPage(sync));
        }));
        AddBody(Action(Tx("Use existing or synced servers", "استفاده از سرورهای موجود یا همگام‌شده"), Ready));
        AddBody(Action(Tx("Back", "بازگشت"), () => { Account(); return Task.CompletedTask; }));
        AddBody(Action(Tx("Set up later", "بعداً تنظیم می‌کنم"), () => Finish(false)));
    }
    private async Task Ready()
    {
        var count = (await _s.Profiles.GetAllAsync(_s.Lifetime)).Count;
        if (count == 0) { Sources(Tx("No servers yet. Check your link or complete device sync.", "هنوز سروری اضافه نشده؛ لینک را بررسی یا همگام‌سازی را کامل کن.")); return; }
        _symbol=SetupSymbol.Check; _hero.Morph(_symbol);
        Page(Tx($"{count} servers ready", $"{count} سرور آماده است"), Tx("Choose yourself, or let Smart Connect pick when you connect.", "خودت انتخاب کن یا انتخاب را هنگام اتصال به حالت هوشمند بسپار."));
        AddBody(Action(Tx("Use Smart Connect", "انتخاب هوشمند"), async () => { _s.Settings.Update(s => s with { Connection = s.Connection with { SmartMode = true } }); await Finish(false); }, true));
        AddBody(Action(Tx("Choose a server", "انتخاب سرور"), () => Finish(true)));
    }
    private async Task Finish(bool choose)
    {
        if (_finishing) { return; } _finishing = true; _loginForm.CancelSetupLogin();
        BackgroundColor = Color.FromArgb("#0C0D10"); _body.Clear(); _step.Text = "IBOX";
        _step.TextColor = Colors.LightGray; _step.HorizontalTextAlignment = TextAlignment.Center;
        _hero.IsVisible = false;
        var welcome = new Label { Text = "Welcome", FontSize = 60, FontFamily = "OpenSansSemibold", TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center, Opacity = Reduced ? 1 : 0 }; AddBody(welcome);
        if (!Reduced)
        {
            var fade = welcome.FadeToAsync(1, 2000, Easing.CubicOut);
            await Task.Yield();
            for (var frame = 0; frame <= 70; frame++)
            {
                if (OperatingSystem.IsAndroidVersionAtLeast(31) && welcome.Handler?.PlatformView is global::Android.Widget.TextView native)
                {
                    var radius = (float)(18 * Math.Pow(1 - frame / 70d, 3));
                    native.SetRenderEffect(radius > 0.1f ? global::Android.Graphics.RenderEffect.CreateBlurEffect(radius, radius, global::Android.Graphics.Shader.TileMode.Clamp!) : null);
                }
                await Task.Delay(33, _s.Lifetime);
            }
            await fade;
        }
        await Task.Delay(3000, _s.Lifetime);
        AddBody(new Label { Text = Tx("Applying your settings…", "در حال اعمال تنظیمات…"), TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center });
        _s.Settings.Update(s => s with { Ui = s.Ui with { OnboardingDone = true, TourSeen = true } }); _s.Ibox.MarkSignInOffered();
        await Task.Delay(1000, _s.Lifetime);
        if (choose) { MainNav.Current?.Select(1, raise: true); }
        var shell = Shell.Current;
        if (!Reduced) { shell.Opacity = 0; shell.TranslationY = 12; }
        await Navigation.PopModalAsync(animated: false);
        if (!Reduced) { await Task.WhenAll(shell.FadeToAsync(1, 650), shell.TranslateToAsync(0, 0, 700, Easing.CubicOut)); }
    }
}
