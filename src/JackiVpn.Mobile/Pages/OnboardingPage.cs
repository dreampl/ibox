using JackiVpn.Mobile.Controls;
using JackiVpn.Domain.Visuals;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Pages;

public sealed class OnboardingPage : ContentPage
{
    private readonly MobileServices _s;
    private readonly Func<bool,Task>? _complete;
    private readonly VerticalStackLayout _body = new() { Spacing = 10 };
    private readonly VerticalStackLayout _forms = new() { Spacing = 8 };
    private readonly VerticalStackLayout _footer = new() { Spacing = 4 };
    private readonly Label _step = new() { FontSize = 11, HorizontalTextAlignment = TextAlignment.Center };
    private readonly IboxAccountPage _loginForm;
    private readonly Grid _actions = new() { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8, RowSpacing = 8 };
    private readonly SetupGlyph _hero = new() { WidthRequest = 96, HeightRequest = 96, HorizontalOptions = LayoutOptions.Center };
    private readonly SetupGlow _glow = new();
    private readonly SetupSculpture _sculpture=new();
    private readonly Grid _heroPanel=new() {HorizontalOptions=LayoutOptions.Center};
    private readonly HorizontalStackLayout _dots = new() { Spacing = 7, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 10, 0, 0) };
    private readonly VerticalStackLayout _panel;
    private readonly Grid _root;
    private int _tileCount, _phase, _travel = 1;
    private bool _busy, _finishing, _visible;
    private bool Reduced => Motion.Reduced;
    private bool Compact => Height is > 0 and < 720;
    private static string Tx(string en, string fa) => L.IsPersian ? fa : en;

    public OnboardingPage(MobileServices services,Func<bool,Task>? complete=null)
    {
        _s = services;_complete=complete; _loginForm = new IboxAccountPage(services);
        Motion.Configure(services.Settings.Current.Ui);
        Shell.SetNavBarIsVisible(this, false); Shell.SetTabBarIsVisible(this, false);
        SafeAreaEdges = Microsoft.Maui.SafeAreaEdges.None;
        FlowDirection = L.Flow;
        SetDynamicResource(BackgroundColorProperty, "Bg");
        _heroPanel.Children.Add(_sculpture);_heroPanel.Children.Add(_hero);
        _panel = new VerticalStackLayout
        {
            Spacing = 14, MaximumWidthRequest = 560, HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.End, Children = { _heroPanel, _step, _body, _dots },
        };
        var foreground = new Grid { SafeAreaEdges = new Microsoft.Maui.SafeAreaEdges(Microsoft.Maui.SafeAreaRegions.Container), Children = { _panel } };
        KeyboardAvoidance.Attach(foreground);
        _root = new Grid { SafeAreaEdges = Microsoft.Maui.SafeAreaEdges.None, IsClippedToBounds = true, Children = { _glow, foreground } };
        Content = _root;
        var left = new SwipeGestureRecognizer { Direction = SwipeDirection.Left, Threshold = 45 };
        var right = new SwipeGestureRecognizer { Direction = SwipeDirection.Right, Threshold = 45 };
        left.Swiped += (_, _) => Swipe(forward: !L.IsPersian);
        right.Swiped += (_, _) => Swipe(forward: L.IsPersian);
        _root.GestureRecognizers.Add(left); _root.GestureRecognizers.Add(right);
        SizeChanged += (_, _) => FitViewport();
        HandlerChanged += (_, _) => Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), RefreshBars);
        Welcome();
    }
    protected override void OnAppearing()
    {
        base.OnAppearing(); _visible = true; _glow.Start(); Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150), RefreshBars);
    }
    protected override void OnDisappearing()
    {
        _visible = false; _glow.Stop(); _panel.CancelAnimations(); if (!Navigation.ModalStack.Contains(this)) { _loginForm.CancelSetupLogin(); } base.OnDisappearing();
    }
    protected override bool OnBackButtonPressed()
    {
        if (_busy || _finishing) { return true; }
        if (_phase == 0) {if(_complete is not null){Platform.CurrentActivity?.MoveTaskToBack(true);return true;}return false;}
        _travel = -1; _ = Run(() => { if (_phase == 1) { Welcome(); } else { Account(); } return Task.CompletedTask; });
        return true;
    }
    private void Swipe(bool forward)
    {
        if (_busy || _finishing) { return; }
        if (forward && _phase == 0) { _travel = 1; _ = Run(() => { Account(); return Task.CompletedTask; }); }
        else if (!forward && _phase == 1) { _travel = -1; _ = Run(() => { Welcome(); return Task.CompletedTask; }); }
    }
    private void Page(string title, string detail, int phase, SetupSymbol symbol, bool hero = true)
    {
        SafeAreaEdges=Microsoft.Maui.SafeAreaEdges.None;_step.IsVisible=true;_dots.IsVisible=true;
        _phase = phase;
        _loginForm.CancelSetupLogin();
        _body.Clear(); _forms.Clear(); _footer.Clear(); _actions.Clear(); _actions.RowDefinitions.Clear(); _tileCount = 0;
        _hero.IsVisible = hero; _hero.Reduced = Reduced; _hero.Morph(symbol);
        _heroPanel.IsVisible=hero;
        _step.Text = $"{phase + 1} / 4 · IBOX"; _step.TextColor = Rtl.Res("Text3");
        _body.Add(new Label { Text = title, FontSize = hero ? 28 : 24, FontFamily = "OpenSansSemibold", TextColor = Rtl.Res("Text"), HorizontalTextAlignment = TextAlignment.Center });
        _body.Add(new Label { Text = detail, FontSize = 13, TextColor = Rtl.Res("Text2"), HorizontalTextAlignment = TextAlignment.Center });
        _body.Add(_forms); _body.Add(_actions); _body.Add(_footer);
        _dots.Clear();
        for (var i = 0; i < 4; i++)
        {
            _dots.Add(new Border { WidthRequest = i == phase ? 20 : 6, HeightRequest = 6, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 3 }, BackgroundColor = Rtl.Res(i == phase ? "Primary2" : "Divider") });
        }
        _glow.Select(symbol);
        FitViewport();
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), RefreshBars);
        Arrive();
    }
    private void FitViewport()
    {
        if(Width>0) {_panel.WidthRequest=Math.Min(560,Width-48);}
        _panel.Margin = new Thickness(24, Compact ? 8 : 16, 24, Compact ? 18 : Math.Clamp(Height * 0.04, 28, 48));
        _panel.Spacing = Compact ? 8 : 14; _body.Spacing = Compact ? 8 : 10; _forms.Spacing = Compact ? 5 : 8;
        _heroPanel.WidthRequest=_heroPanel.HeightRequest=Compact?(_phase==0?160:100):(_phase==0?220:156);
        _hero.WidthRequest=_hero.HeightRequest=Compact?40:52;
        _hero.VerticalOptions=LayoutOptions.Center;
        _actions.HorizontalOptions = Compact ? LayoutOptions.Center : LayoutOptions.Fill;
        _actions.WidthRequest = Compact ? Math.Min(Math.Max(0, Width - 48), 268) : -1;
        foreach (var section in _forms.Children.OfType<Grid>().Where(g => g.ColumnDefinitions.Count == 3))
        {
            section.HorizontalOptions = Compact ? LayoutOptions.Center : LayoutOptions.Fill;
            section.WidthRequest = Compact ? Math.Min(Math.Max(0, Width - 48), 244) : -1;
        }
        if (_body.Children.FirstOrDefault() is Label title) { title.FontSize = Compact || !_hero.IsVisible ? 24 : 28; }
    }
    private void RefreshBars()
    {
        if (Handler?.PlatformView is not global::Android.Views.View view) { return; }
        if (!_visible) { return; }
        if (Platform.CurrentActivity is AndroidX.Fragment.App.FragmentActivity activity)
        {
            var window = FindWindow(activity.SupportFragmentManager) ?? activity.Window;
            if (window is not null)
            {
                window.SetSoftInputMode(global::Android.Views.SoftInput.AdjustResize);
                window.NavigationBarContrastEnforced = false;
                AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(window, false);
                if (!OperatingSystem.IsAndroidVersionAtLeast(35))
                {
                    window.StatusBarContrastEnforced = false;
                    window.SetStatusBarColor(global::Android.Graphics.Color.Transparent);
                    window.SetNavigationBarColor(global::Android.Graphics.Color.Transparent);
                }
            }
            global::Android.Views.Window? FindWindow(AndroidX.Fragment.App.FragmentManager manager)
            {
                foreach (var fragment in manager.Fragments)
                {
                    if (fragment is AndroidX.Fragment.App.DialogFragment { Dialog.Window: { } dialogWindow }
                        && dialogWindow.DecorView?.WindowToken?.Equals(view.WindowToken) == true) { return dialogWindow; }
                    if (fragment.IsAdded && FindWindow(fragment.ChildFragmentManager) is { } child) { return child; }
                }
                return null;
            }
        }
        var light = Rtl.Res("Text").Red < 0.5;
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && view.WindowInsetsController is { } controller)
        {
            var status = (int)global::Android.Views.WindowInsetsControllerAppearance.LightStatusBars;
            var nav = (int)global::Android.Views.WindowInsetsControllerAppearance.LightNavigationBars;
            controller.SetSystemBarsAppearance((light && !_finishing ? status : 0) | (light ? nav : 0), status | nav);
        }
        else if (Platform.CurrentActivity?.Window is { } window)
        {
            var compat = AndroidX.Core.View.WindowCompat.GetInsetsController(window, view);
            if (compat is null) { return; }
            compat.AppearanceLightStatusBars = light && !_finishing; compat.AppearanceLightNavigationBars = light;
        }
    }
    private void Arrive()
    {
        _panel.CancelAnimations();
        if (Reduced) { _panel.Opacity = 1; _panel.TranslationX = 0; return; }
        _panel.Scale=.985;_panel.Opacity = 0; _panel.TranslationX = _travel * (L.IsPersian ? -1 : 1) * 24;
        _ = Task.WhenAll(_panel.FadeToAsync(1, Motion.Enhanced ? 380u : 280u, Easing.CubicOut), _panel.TranslateToAsync(0, 0, Motion.Enhanced ? 480u : 320u, Easing.CubicOut),_panel.ScaleToAsync(1,480,Easing.CubicOut));
        _travel = 1;
    }
    private async Task Run(Func<Task> action)
    {
        if (_busy || _finishing) { return; }
        _busy = true;
        try
        {
            if (!Reduced) {var direction=_travel*(L.IsPersian?-1:1);await Task.WhenAll(_panel.FadeToAsync(0,180,Easing.CubicIn),_panel.TranslateToAsync(-direction*28,0,220,Easing.CubicInOut),_panel.ScaleToAsync(.985,220,Easing.CubicInOut));}
            await action();
        }
        catch (OperationCanceledException) { if (!_finishing) { Arrive(); } }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _finishing = false; Arrive();
            _forms.Add(new Label { Text = Security.SecretRedactor.Redact(ex.Message), TextColor = Rtl.Res("Danger"), FontSize = 12 });
        }
        finally { _busy = false; }
    }
    private void AddBody(View view)
    {
        if (view is SetupTile tile)
        {
            var row = _tileCount / 3; var col = _tileCount % 3;
            if (col == 0) { _actions.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); }
            _actions.Add(tile, col, row); _tileCount++;
        }
        else { _forms.Add(view); }
    }
    private SetupTile Action(string text, Func<Task> action, bool primary = false, SetupSymbol? symbol = null)
    {
        var button = new Button(); var visual = symbol ?? SetupSymbols.ForLabel(text);
        var tile = new SetupTile(button, text, Reduced, visual);
        button.Pressed += (_, _) => { _hero.Morph(visual); _glow.Select(visual); };
        button.Clicked += async (_, _) => await Run(action);
        return tile;
    }
    private Button Footer(string label, Action action)
    {
        var button = new Button { Text = label, FontSize = 12, MinimumHeightRequest = 44, BackgroundColor = Colors.Transparent, TextColor = Rtl.Res("Text2"), Padding = new Thickness(8, 4) };
        button.Clicked += async (_, _) => await Run(() => { action(); return Task.CompletedTask; });
        _footer.Add(button); return button;
    }
    private void Welcome()
    {
        Page(Tx("Welcome to IBOX", "به ایباکس خوش آمدی"), Tx("Your servers, your devices.\nA few simple steps and you're ready.", "سرورها و دستگاه‌هایت، کنار هم.\nبا چند قدم ساده آمادهٔ اتصال شو."), 0, SetupSymbol.Brand);
        var next = new Button { Text = Tx("Get started", "شروع کنیم"), CornerRadius = 16, HeightRequest = 52, BackgroundColor = Rtl.Res("Primary2"), TextColor = Colors.White, Margin = new Thickness(0, 16, 0, 0) };
        next.Clicked += async (_, _) => await Run(() => { Account(); return Task.CompletedTask; });
        _footer.Add(next);
        _footer.Add(new Label { Text = Tx("Swipe to continue", "برای ادامه ورق بزن"), FontSize = 11, TextColor = Rtl.Res("Text3"), HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 0) });
    }
    private void Account()
    {
        Page(Tx("How would you like to connect?", "چطور می‌خواهی وارد شوی؟"), Tx("Choose Telegram, bring a link, or sync another device.", "تلگرام، لینک خودت یا همگام‌سازی با دستگاه دیگر را انتخاب کن."), 1, SetupSymbol.Telegram);
        AddBody(Action(Tx("Sign in with Telegram", "ورود با تلگرام"), async () =>
        {
            if (_s.Ibox.SignedIn) { await Import(); return; }
            Page(Tx("Connect your Telegram account", "حساب تلگرامت را وصل کن"), Tx("Approve in Telegram, then return here.", "ورود را در تلگرام تأیید کن و به اینجا برگرد."), 1, SetupSymbol.Telegram, hero: false);
            AddBody(_loginForm.SignIn(_s.Ibox.Account.Login, "IBOX", result => { _s.Ibox.SignIn(result); _ = Import(); }, null, autoStart: true));
            Footer(Tx("Other ways to connect", "روش‌های دیگر اتصال"), Account);
        }, true, SetupSymbol.Telegram));
        AddBody(Action(Tx("Subscription or config link", "لینک اشتراک یا کانفیگ"), () => { Sources(); return Task.CompletedTask; }, symbol: SetupSymbol.Link));
        AddBody(Action(Tx("Sync with another device", "همگام‌سازی با دستگاه دیگر"), OpenSync, symbol: SetupSymbol.Sync));
        Footer(Tx("Advanced setup · appearance & language", "تنظیمات پیشرفته · ظاهر و زبان"), Advanced);
        Footer(Tx("Set up later", "بعداً تنظیم می‌کنم"), () => _ = Finish(false));
    }
    private void Advanced()
    {
        Page(Tx("Make IBOX yours", "ایباکس به سلیقهٔ تو"), Tx("You can change these later in Settings.", "بعداً هم از تنظیمات برنامه قابل تغییرند."), 1, SetupSymbol.Display, hero: false);
        _body.Remove(_actions);
        Grid Section(string heading)
        {
            _forms.Add(new Label { Text = heading, FontFamily = "OpenSansSemibold", TextColor = Rtl.Res("Text"), FontSize = 15 });
            var grid = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8 }; _forms.Add(grid); return grid;
        }
        var themes = Section(Tx("Appearance", "ظاهر برنامه")); var column = 0;
        foreach (var (label, theme, icon) in new[] { (Tx("Dark", "تاریک"), Domain.Settings.AppTheme.Dark, SetupSymbol.Dark), (Tx("Light", "روشن"), Domain.Settings.AppTheme.Light, SetupSymbol.Light), (Tx("System", "سیستم"), Domain.Settings.AppTheme.System, SetupSymbol.Display) })
        {
            var tile = Action(label, () => { _s.Settings.Update(s => s with { Ui = s.Ui with { Theme = theme } }); Appearance.Apply(theme); Advanced(); _glow.Select(icon); return Task.CompletedTask; }, symbol: icon);
            tile.SetSelected(_s.Settings.Current.Ui.Theme == theme || theme == Domain.Settings.AppTheme.Dark && _s.Settings.Current.Ui.Theme is Domain.Settings.AppTheme.Gray or Domain.Settings.AppTheme.Black or Domain.Settings.AppTheme.Blue);
            themes.Add(tile, column++, 0);
        }
        var languages = Section(Tx("Language", "زبان برنامه")); column = 0;
        foreach (var (label, code) in new[] { ("فارسی", "fa"), ("English", "en"), (Tx("System language", "زبان سیستم"), "auto") })
        {
            var tile = Action(label, () => { _s.Settings.Update(s => s with { Ui = s.Ui with { Language = code } }); L.Instance.Apply(code); FlowDirection = L.Flow; Advanced(); _glow.Select(SetupSymbol.Language); return Task.CompletedTask; }, symbol: SetupSymbol.Language);
            tile.SetSelected(_s.Settings.Current.Ui.Language == code); languages.Add(tile, column++, 0);
        }
        Footer(Tx("Motion & effects", "حرکت و جلوه‌ها"), Graphics);
        Footer(Tx("Continue", "ادامه"), Account);
        FitViewport();
    }
    private void Graphics()
    {
        Page(L.Get("Visual_Title"), L.Get("Visual_Hint"), 1, SetupSymbol.Smart);
        if(Motion.AnimationFreeBuild) {AddBody(new Label {Text=Tx("This edition has no animations. Use Enhanced for animated effects.","این نسخه بدون انیمیشن است. برای جلوه‌های متحرک از خروجی Enhanced استفاده کن."),FontSize=13});Footer(Tx("Continue","ادامه"),Advanced);return;}
        var selected = _s.Settings.Current.Ui.ReduceMotion ? "reduced" : Motion.Profile;
        foreach (var (label, profile, icon) in new[] { (L.Get("Visual_Lightweight"), "lightweight", SetupSymbol.Later), (L.Get("Visual_Enhanced"), "enhanced", SetupSymbol.Smart), (L.Get("Visual_Reduced"), "reduced", SetupSymbol.Check) })
        {
            var tile = Action(label, () =>
            {
                _s.Settings.Update(s => s with { Ui = s.Ui with { MobileVisualProfile = profile == "enhanced" ? "enhanced" : "lightweight", ReduceMotion = profile == "reduced" } });
                Motion.Configure(_s.Settings.Current.Ui); _glow.Start(); Graphics(); _glow.Select(icon); return Task.CompletedTask;
            }, symbol: icon);
            tile.SetSelected(selected == profile); AddBody(tile);
        }
        Footer(Tx("Continue", "ادامه"), Advanced);
    }
    private async Task OpenSync()
    {
        Page(Tx("Sync your devices", "دستگاه‌هایت را همگام کن"), Tx("Complete device sync, then return to use the imported servers.", "همگام‌سازی را کامل کن و برای استفاده از سرورها برگرد."), 2, SetupSymbol.Sync);
        AddBody(Action(Tx("Use existing or synced servers", "استفاده از سرورهای موجود یا همگام‌شده"), Ready, symbol: SetupSymbol.Check));
        Footer(Tx("Back", "بازگشت"), Account);
        var sync = new EcosystemPage(new ViewModels.EcosystemViewModel(_s));
        var close = new ToolbarItem { Text = Tx("Done", "تمام") }; close.Clicked += async (_, _) => await Navigation.PopModalAsync(); sync.ToolbarItems.Add(close);
        await Navigation.PushModalAsync(new NavigationPage(sync));
    }
    private async Task Import()
    {
        Page(Tx("Adding your subscriptions", "در حال افزودن اشتراک‌ها"), Tx("Reading your IBOX account…", "در حال خواندن حساب IBOX…"), 2, SetupSymbol.Sync);
        try { await _s.AccountImport.ImportAsync(null, _s.Lifetime); await Ready(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Sources(Security.SecretRedactor.Redact(ex.Message)); }
    }
    private void Sources(string? note = null)
    {
        Page(Tx("Add your servers", "سرورهایت را اضافه کن"), note ?? Tx("Paste a subscription or config link.", "لینک اشتراک یا کانفیگ را وارد کن."), 2, SetupSymbol.Link);
        AddBody(new Border {Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["GlassInput"],Padding=new Thickness(12,8),Content=StyledPrompt.LinkEditor(Tx("Subscription or config link", "لینک اشتراک یا کانفیگ"),84).Also(link =>
        {
            link.SetDynamicResource(Editor.TextColorProperty, "Text"); link.SetDynamicResource(Editor.PlaceholderColorProperty, "Text3");
            void EditLayout(bool editing)
            {
                if(_phase!=2 || _finishing)return;
                _heroPanel.IsVisible=!editing;_step.IsVisible=!editing;_dots.IsVisible=!editing;
                foreach(var label in _body.Children.Take(2).OfType<Label>())label.IsVisible=!editing;
                FitViewport();
            }
            link.Focused+=(_,_)=>EditLayout(true);link.Unfocused+=(_,_)=>EditLayout(false);
            AddBody(Action(Tx("Add and continue", "افزودن و ادامه"), async () =>
            {
                var text = link.Text?.Trim() ?? ""; if (text.Length == 0) { throw new ArgumentException(Tx("Paste a link first.", "ابتدا لینک را وارد کن.")); }
                if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                {
                    var sub = await _s.SubscriptionService.AddAsync(text, null, null, _s.Lifetime);
                    if (sub.ProfileCount == 0) { throw new InvalidOperationException(sub.LastError ?? "No servers returned."); }
                }
                else
                {
                    if(_s.Parser.Parse(text,new JackiVpn.Subscriptions.Parsing.ParseContext()).Profiles.Count==0)
                        throw new ArgumentException(Tx("No valid config was found. Check the link and try again.","کانفیگ معتبری پیدا نشد؛ لینک را بررسی کن و دوباره تلاش کن."));
                    await _s.ProfileService.ImportTextAsync(text, _s.Lifetime);
                }
                await Ready();
            }, true, SetupSymbol.Forward));
        })});
        AddBody(Action(Tx("Sync with another device", "همگام‌سازی با دستگاه دیگر"), OpenSync, symbol: SetupSymbol.Sync));
        AddBody(Action(Tx("Use existing or synced servers", "استفاده از سرورهای موجود یا همگام‌شده"), Ready, symbol: SetupSymbol.Check));
        Footer(Tx("Back", "بازگشت"), Account);
    }
    private async Task Ready()
    {
        var count = (await _s.Profiles.GetAllAsync(_s.Lifetime)).Count;
        if (count == 0) { Sources(Tx("No servers yet. Check your link or complete device sync.", "هنوز سروری اضافه نشده؛ لینک را بررسی یا همگام‌سازی را کامل کن.")); return; }
        Page(Tx($"{count} servers ready", $"{count} سرور آماده است"), Tx("Choose yourself, or let Smart Connect pick when you connect.", "خودت انتخاب کن یا انتخاب را هنگام اتصال به حالت هوشمند بسپار."), 3, SetupSymbol.Check);
        AddBody(Action(Tx("Use Smart Connect", "انتخاب هوشمند"), async () => { _s.Settings.Update(s => s with { Connection = s.Connection with { SmartMode = true } }); await Finish(false); }, true, SetupSymbol.Smart));
        AddBody(Action(Tx("Choose a server", "انتخاب یک سرور"), () => Finish(true), symbol: SetupSymbol.Servers));
        Footer(Tx("Back", "بازگشت"), Account);
    }
    private async Task Finish(bool choose)
    {
        if (_finishing) { return; } _finishing = true; _loginForm.CancelSetupLogin();
        _glow.Stop(); _glow.IsVisible = false; _hero.IsVisible = false; _dots.IsVisible = false;
        _root.Background = new SolidColorBrush(Color.FromArgb("#0C0D10"));
        RefreshBars();
        _panel.CancelAnimations(); _panel.TranslationX = 0; _panel.Opacity = 1; _panel.VerticalOptions = LayoutOptions.Center;
        _body.Clear(); _step.Text = "IBOX"; _step.TextColor = Colors.LightGray;
        var welcome = new Label { Text = "Welcome", FontSize = 58, FontFamily = "OpenSansSemibold", TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center, Opacity = Reduced ? 1 : 0 };
        _body.Add(welcome);
        if (!Reduced)
        {
            var fade = welcome.FadeToAsync(1, Motion.Enhanced ? 2000u : 1200u, Easing.CubicOut);
            if (Motion.Enhanced && OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                await Task.Yield();
                for (var frame = 0; frame <= 45; frame++)
                {
                    if (!_visible) { break; }
                    if (welcome.Handler?.PlatformView is global::Android.Widget.TextView native)
                    {
                        var radius = (float)(14 * Math.Pow(1 - frame / 45d, 3));
                        native.SetRenderEffect(radius > 0.1f ? global::Android.Graphics.RenderEffect.CreateBlurEffect(radius, radius, global::Android.Graphics.Shader.TileMode.Clamp!) : null);
                    }
                    await Task.Delay(33, _s.Lifetime);
                }
            }
            await fade;
        }
        await Task.Delay(Reduced?200:3000, _s.Lifetime);
        _body.Add(new Label { Text = Tx("Applying your settings…", "در حال اعمال تنظیمات…"), TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center });
        _s.Settings.Update(s => s with { Ui = s.Ui with { OnboardingDone = true, TourSeen = true } }); _s.Ibox.MarkSignInOffered();
        await Task.Delay(Reduced?0:800, _s.Lifetime);
        if(_complete is not null) await _complete(choose);
        else if (choose) { MainNav.Current?.Select(1, raise: true); }
        var shell = Shell.Current;
        if (!Reduced) { shell.Opacity = 0; shell.TranslationY = 8; }
        if(Navigation.ModalStack.Contains(this)) await Navigation.PopModalAsync(animated: false);
        if (!Reduced) { await Task.WhenAll(shell.FadeToAsync(1, 450), shell.TranslateToAsync(0, 0, 500, Easing.CubicOut)); }
        if(shell is AppShell appShell)await appShell.AnimateMainAsync();
    }
}
