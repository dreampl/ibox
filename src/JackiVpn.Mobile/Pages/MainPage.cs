using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.ViewModels;
using JackiVpn.Mobile.Views;
using Microsoft.Extensions.Logging;

namespace JackiVpn.Mobile.Pages;

/// <summary>Access to the floating bar from the views (the power button mirrors the connection).</summary>
public static class MainNav
{
    public static FloatingNavBar? Current { get; set; }
}

/// <summary>
/// The app's single main screen: four tabs hosted in one page (so switching can use custom transitions), the
/// floating glass navigation bar with the power button, the progressive blur/fade above it, and the drawer host.
/// </summary>
public sealed class MainPage : ContentPage
{
    private readonly IServiceProvider _services;
    private readonly Grid _host = new();
    private readonly FloatingNavBar _nav = new();
    private readonly BottomSheetHost _sheet = new();
    private readonly FocusOverlay _focus = new();
    private readonly MusicOverlay _music;
    private readonly View?[] _views = new View?[4];
    private int _current = -1;
    private bool _switching;
    private bool _rebuildPending;
    private bool _rebuildQueued;
    private Task? _preparing;
    private readonly TaskCompletionSource _ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task Ready=>_ready.Task;
    public async Task RevealEntryAsync() {await Ready;if(_views[_current] is HomeView home)await home.EnterSectionsAsync();else if(_views[_current] is {} view)await Motion.EnterAsync(view);}

    public MainPage(IServiceProvider services)
    {
        _services = services;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        Background = (Brush)Microsoft.Maui.Controls.Application.Current!.Resources["PageGradient"];
        FlowDirection = L.Flow;
        MainNav.Current = _nav;
        BottomSheetHost.Current = _sheet;
        FocusOverlay.Current = _focus;
        BlurBackdrop.Source = _host;

        // Content gets blurrier and darker towards the bottom, under the floating bar.
        var floor = new Grid
        {
            VerticalOptions = LayoutOptions.End,
            HeightRequest = 170,
            InputTransparent = true,
            Children =
            {
                new BoxView().Also(v=>v.SetDynamicResource(VisualElement.BackgroundProperty,"BottomScrim")),
            },
        };

        var releaseChip=new Button { Text="↑ IBOX",FontSize=12,CornerRadius=16,HeightRequest=34,Padding=new Thickness(14,0),HorizontalOptions=LayoutOptions.End,VerticalOptions=LayoutOptions.Start,Margin=new Thickness(12,4),BackgroundColor=Rtl.Res("Surface2"),TextColor=Rtl.Res("Text"),IsVisible=false };
        var app=Resolve<Services.MobileServices>();
        _music=new MusicOverlay(app);
        EventHandler updatesChanged=(_,_)=>MainThread.BeginInvokeOnMainThread(()=>{ releaseChip.IsVisible=app.Updates.ShouldOffer; releaseChip.Text="↑ IBOX "+app.Updates.Available?.VersionText+" · "+(L.IsPersian?"تازه‌ها":"What's new"); });
        releaseChip.Clicked+=async(_,_)=>await Navigation.PushModalAsync(new NavigationPage(new ReleasePage(app,Resolve<SettingsViewModel>())));
        EventHandler appearanceChanged=(_,_)=>MainThread.BeginInvokeOnMainThread(()=>{ Background=(Brush)Microsoft.Maui.Controls.Application.Current!.Resources["PageGradient"]; _nav.RefreshAppearance(); Rebuild(); });
        Content = new Grid { Children = { _host, floor, _nav, releaseChip, _sheet, _focus, _music } };
        _nav.SelectedChanged += (_, i) => _ = ShowAsync(i);
        _nav.AddTapped += (_, _) => _ = AddAsync();
        var servers=Resolve<ServersViewModel>();
        EventHandler navigated=(_,_)=>MainThread.BeginInvokeOnMainThread(()=>_nav.Select(0,raise:true));
        EventHandler languageChanged=(_,_)=>MainThread.BeginInvokeOnMainThread(Rebuild);
        var subscribed=false;
        Unloaded+=(_,_)=>
        {
            if(!subscribed)return;subscribed=false;
            app.Updates.Changed-=updatesChanged;Services.Appearance.Changed-=appearanceChanged;
            servers.Navigated-=navigated;L.LanguageChanged-=languageChanged;
        };
        Loaded += async (_, _) =>
        {
            if(!subscribed)
            {
                subscribed=true;app.Updates.Changed+=updatesChanged;Services.Appearance.Changed+=appearanceChanged;
                servers.Navigated+=navigated;L.LanguageChanged+=languageChanged;
                updatesChanged(this,EventArgs.Empty);
            }
            if (_current < 0)
            {
                await ShowAsync(0);
            }

            _ready.TrySetResult();
            var homeVm = Resolve<HomeViewModel>();
            _nav.SetPower(homeVm.PowerVisual, homeVm.AccentGradient, homeVm.AccentColor);

            await Resolve<Services.MobileServices>().InitializeAsync();
            try {await PrepareTabsAsync();}
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {Resolve<Services.MobileServices>().Logger.LogWarning(ex,"Optional page preparation failed");}
            await FirstRunChecksAsync();
        };
    }

    private bool _checked;

    /// <summary>The introduction on first start; afterwards, a report from a crash last time (shared only if the user wants).</summary>
    private async Task FirstRunChecksAsync()
    {
        if (_checked)
        {
            return;
        }

        _checked = true;
        try
        {
            var app = Resolve<Services.MobileServices>();
            await app.InitializeAsync();
            Motion.Configure(app.Settings.Current.Ui);
            Services.Appearance.Apply(app.Settings.Current.Ui.Theme);
            L.Instance.Apply(app.Settings.Current.Ui.Language);
            if (!app.Settings.Current.Ui.OnboardingDone)
            {
                await Navigation.PushModalAsync(new OnboardingPage(app), animated: false);
                return;
            }

            if (app.Ibox.ShouldOfferSignIn)
            {
                // Installed before the Telegram account existed: offered once, optional.
                await Shell.Current.Navigation.PushAsync(new IboxAccountPage(app, firstRun: true));
            }

            var crash = MainApplication.CrashFile;
            if (File.Exists(crash))
            {
                var share = await DisplayAlertAsync(L.Get("Crash_Title"), L.Get("Crash_Text"), L.Get("Crash_Share"), L.Get("Crash_Dismiss"));
                var copy = Path.Combine(FileSystem.CacheDirectory, "jackivpn-crash.txt");
                File.Move(crash, copy, overwrite: true);
                if (share)
                {
                    await Share.Default.RequestAsync(new ShareFileRequest { Title = "IBOX crash report", File = new ShareFile(copy, "text/plain") });
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Optional; never block the main screen.
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_current is 1 or 2)
        {
            _ = RefreshAsync(_current);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if(Navigation.NavigationStack.LastOrDefault() is { } top && top!=this) { return false; }
        if(_music.IsOpen) { _music.Hide();return true; }
        if (_focus.IsOpen) { _focus.Close(); return true; }
        if (_sheet.IsOpen)
        {
            _ = _sheet.HideAsync();
            return true;
        }

        if (_current != 0)
        {
            _nav.Select(0, raise: true);
            return true;
        }

        return base.OnBackButtonPressed();
    }

    private Task PrepareTabsAsync()=>_preparing??=PrepareCoreAsync();
    private async Task PrepareCoreAsync()
    {

        try
        {
            for(var i=0;i<_views.Length;i++)
            {
                var view=_views[i]??=Create(i);
                if(!_host.Children.Contains(view)) { _host.Children.Add(view); }
                SetTabState(view,i==_current);
                await Task.Delay(100);
            }
            await Task.Yield();
            await Task.WhenAll(Enumerable.Range(0,_views.Length).Select(RefreshAsync));
            if(Handler?.MauiContext is { } context) { await Services.PageNavigation.PrepareAsync(_services,context,Width,Height); }
        }
        finally
        {
            for(var i=0;i<_views.Length;i++) { if(_views[i] is { } view) { SetTabState(view,i==_current); } }

        }
    }

    private View Create(int index) => index switch
    {
        0 => new HomeView(Resolve<HomeViewModel>()),
        1 => new ServersView(Resolve<ServersViewModel>()),
        2 => new SubscriptionsView(Resolve<SubscriptionsViewModel>()),
        _ => new SettingsView(Resolve<SettingsViewModel>()),
    };

    private T Resolve<T>() where T : notnull => (T)_services.GetService(typeof(T))!;

    private async Task ShowAsync(int index)
    {
        // Keep the latest selection if a rebuild is already changing the host.
        _wanted = index;
        if (_switching)
        {
            return;
        }

        while (_wanted != _current)
        {
            await SwitchAsync(_wanted);
        }
    }

    private int _wanted = -1;

    private async Task SwitchAsync(int index)
    {
        _switching = true;
        try
        {
            var previousIndex=_current;
            var previous = _current >= 0 ? _views[_current] : null;
            var fresh=_views[index] is null;
            var view = _views[index] ??= Create(index);
            if (!_host.Children.Contains(view))
            {
                _host.Children.Add(view);
            }

            _current = index;
            if(fresh) {_ = RefreshAsync(index);}
            if (previous is not null)
            {
                SetTabState(previous,false);
            }
            view.CancelAnimations();view.TranslationX=0;view.Scale=1;SetTabState(view,true);
            if(previous is not null)Motion.RevealPage(view,Math.Sign(index-previousIndex)*(L.IsPersian?-1:1));
            await Task.CompletedTask;
        }
        finally
        {
            _switching = false;
            if(_rebuildPending) { _rebuildPending=false;MainThread.BeginInvokeOnMainThread(Rebuild); }
        }
    }

    private static void SetTabState(View view,bool active)
    {
        Motion.ResetPageTransition(view);
        view.IsVisible=true;
        if(view.Handler?.PlatformView is not global::Android.Views.View) {view.Opacity=active?1:0;view.InputTransparent=!active;}
        if(view is HomeView home) {home.SetActive(active);}
        if(view.Handler?.PlatformView is global::Android.Views.View native)
        {
            view.InputTransparent=false;view.Opacity=1;
            // Invisible keeps the measured native tree without propagating input changes through every row.
            native.Visibility=active?global::Android.Views.ViewStates.Visible:global::Android.Views.ViewStates.Invisible;
            native.ImportantForAccessibility=active?global::Android.Views.ImportantForAccessibility.Auto:global::Android.Views.ImportantForAccessibility.NoHideDescendants;
            if(!active) {native.ClearFocus();}
        }
    }

    private async Task RefreshAsync(int index)
    {
        switch (_views[index])
        {
            case HomeView home:
                await home.AppearAsync();
                break;
            case ServersView s:
                await s.AppearAsync();
                break;
            case SubscriptionsView sub:
                await sub.AppearAsync();
                break;
        }
    }

    /// <summary>The "+" button: add servers from a QR code, the clipboard or a typed link.</summary>
    private async Task AddAsync()
    {
        var choice = await Sheets.ActionsAsync(L.Get("Add_Title"),
            ("scan", L.Get("Add_Scan"), "qr", false),
            ("paste", L.Get("Add_Paste"), "paste", false),
            ("link", L.Get("Add_Link"), "globe", false));
        string? text = null;
        switch (choice)
        {
            case "scan":
                if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
                {
                    await DisplayAlertAsync(L.Get("Add_Scan"), L.Get("Qr_Denied"), L.Get("Ok"));
                    return;
                }

                if (Platform.CurrentActivity is { } activity)
                {
                    text = await Platforms.Android.QrScanActivity.ScanAsync(activity);
                }

                break;
            case "paste":
                text = Clipboard.Default.HasText ? await Clipboard.Default.GetTextAsync() : null;
                if (string.IsNullOrWhiteSpace(text))
                {
                    await DisplayAlertAsync(L.Get("Add_Paste"), L.Get("Add_Empty"), L.Get("Ok"));
                    return;
                }

                break;
            case "link":
                text = await JackiVpn.Mobile.Controls.Sheets.PromptAsync(L.Get("Add_Link"), L.Get("Srv_ImportPrompt"), L.Get("Srv_Import"), L.Get("Cancel"), maxLength: 1_000_000, keyboard:Keyboard.Url);
                break;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Show the result where the servers are listed.
        _nav.Select(1, raise: true);
        await Resolve<ServersViewModel>().ImportTextAsync(text);
        await Resolve<HomeViewModel>().RefreshCountriesAsync(force:true);
    }

    /// <summary>Language switch: rebuild every view so texts and the reading direction change everywhere (the bar relabels itself).</summary>
    private void Rebuild()
    {
        if(_rebuildQueued) {return;}_rebuildQueued=true;
        Dispatcher.Dispatch(()=> { _rebuildQueued=false;RebuildCore(); });
    }
    private void RebuildCore()
    {
        if(_switching) { _rebuildPending=true;return; }
        FlowDirection = L.Flow;
        Resolve<HomeViewModel>().Relocalize();
        Resolve<ServersViewModel>().Relocalize();
        var keep = Math.Max(0, _current);
        _host.Children.Clear();
        Services.PageNavigation.Reset();_preparing=null;
        Array.Clear(_views);
        _current = -1;
        _ = ShowAsync(keep);
        _ = PrepareTabsAsync();
        _nav.Select(keep, raise: false, animate: false);
    }
}
