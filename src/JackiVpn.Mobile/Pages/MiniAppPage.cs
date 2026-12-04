using JackiVpn.Application.Account;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Pages;

public sealed class MiniAppPage : ContentPage
{
    private readonly MobileServices _s;
    private readonly bool _music;
    private readonly WebView _web=new() { BackgroundColor=Color.FromArgb("#050505") };
    private readonly Grid _loading=new();
    private readonly SetupGlow _light=new();
    private readonly Label _status=new() { HorizontalTextAlignment=TextAlignment.Center,FontSize=15,Margin=24 };
    private readonly Button _retry=new() { IsVisible=false,HeightRequest=48,CornerRadius=16 };
    private CancellationTokenSource? _load;
    private Uri? _page;
    private bool _reauthTried;
    private Action? _hideMusic,_closeMusic;
    private bool _musicStarted,_musicVisible=true,_released;
    private static string Tx(string en,string fa)=>Localization.L.IsPersian?fa:en;
    public MiniAppPage(MobileServices services,bool music)
    {
        _s=services;_music=music;
        HandlerProperties.SetDisconnectPolicy(_web,HandlerDisconnectPolicy.Manual);
        Shell.SetNavBarIsVisible(this,false);Shell.SetTabBarIsVisible(this,false);
        BackgroundColor=Color.FromArgb("#050505");
        _loading.SetDynamicResource(BackgroundProperty,"BgBrush");_status.SetDynamicResource(Label.TextColorProperty,"Text");
        _retry.Text=Tx("Try again","تلاش دوباره");_retry.Clicked+=(_,_)=> { _reauthTried=false;_ = LoadAsync(); };
        var back=new Button { Text=Tx("Back","بازگشت"),HeightRequest=44,BackgroundColor=Colors.Transparent,TextColor=Rtl.Res("Text2") };
        back.Clicked+=async(_,_)=>await LeaveAsync();
        _loading.Children.Add(_light);
        _loading.Children.Add(new VerticalStackLayout { VerticalOptions=LayoutOptions.Center,Margin=24,Spacing=12,Children={_status,_retry,back} });
        var close=new Button { Text="‹",FontSize=24,HeightRequest=44,WidthRequest=44,CornerRadius=16,Margin=10,HorizontalOptions=LayoutOptions.Start,VerticalOptions=LayoutOptions.Start,BackgroundColor=Color.FromArgb("#AA17181B"),TextColor=Colors.White };
        SemanticProperties.SetDescription(close,Tx("Back to IBOX","بازگشت به ایباکس"));close.Clicked+=async(_,_)=>await LeaveAsync();
        Content=new Grid { Children={_web,close,_loading} };
        if(music)
        {
            var closeAll=new Button { Text="×",FontSize=24,HeightRequest=44,WidthRequest=44,CornerRadius=16,Margin=10,HorizontalOptions=LayoutOptions.End,VerticalOptions=LayoutOptions.Start,BackgroundColor=Color.FromArgb("#AA17181B"),TextColor=Colors.White };
            SemanticProperties.SetDescription(closeAll,Tx("Close music completely","بستن کامل موزیک"));
            closeAll.Clicked+=async(_,_)=> { if(_closeMusic is { } release) {release();} else {await ReleaseMusicAsync();await LeaveAsync();} };
            ((Grid)Content).Children.Add(closeAll);
        }
        _web.Navigating+=OnNavigating;
        _web.Navigated+=(_,e)=> { if(_released || _page is null) { return; } if(e.Result==WebNavigationResult.Success) { _loading.IsVisible=false;_light.Stop();_load?.Cancel();if(_music) { _ = InstallMusicTrackerAsync(); } } else { ShowError(Tx("The mini app could not be loaded. Check your connection and retry.","مینی‌اپ دریافت نشد؛ اتصال را بررسی و دوباره تلاش کن.")); } };
        _web.HandlerChanged+=(_,_)=>
        {
            if(_web.Handler?.PlatformView is global::Android.Webkit.WebView native)
            {
                native.Settings.JavaScriptEnabled=true;native.Settings.DomStorageEnabled=true;native.Settings.MediaPlaybackRequiresUserGesture=false;
                global::Android.Webkit.CookieManager.Instance?.SetAcceptCookie(true);
            }
        };
    }
    public static Task OpenAsync(MobileServices services,bool music)
    {
        if(services.Ibox.SignedIn && music && MusicOverlay.Current is { } host) { return host.OpenAsync(); }
        return Shell.Current.Navigation.PushAsync(services.Ibox.SignedIn?new MiniAppPage(services,music):new IboxAccountPage(services,music));
    }
    internal View MountMusic(Action hide,Action close)
    {
        _hideMusic=hide;_closeMusic=close;var view=(View)Content!;Content=null;return view;
    }
    internal Task ActivateMusicAsync()
    {
        if(_musicStarted) {return Task.CompletedTask;}_musicStarted=true;return LoadAsync();
    }
    internal void SetMusicVisible(bool visible)
    {
        _musicVisible=visible;_light.IsVisible=visible;
        if(visible && _loading.IsVisible) {_light.Start();} else {_light.Stop();}
    }
    private Task LeaveAsync()
    {
        if(_hideMusic is { } hide) {hide();return Task.CompletedTask;}
        return Navigation.PopAsync();
    }
    private const string MusicTracker="""
        (()=>{
          if(window.__iboxPlayback) return true;
          const media=new Set();
          const track=a=>{media.add(a);return a;};
          for(const method of ['play','pause','load']){
            const original=HTMLMediaElement.prototype[method];
            HTMLMediaElement.prototype[method]=function(...args){track(this);return original.apply(this,args);};
          }
          const collect=()=>{document.querySelectorAll('audio,video').forEach(track);return [...media];};
          window.__iboxPlayback=()=>{const list=collect();return list.length?list.some(a=>!a.paused&&!a.ended):null;};
          window.__iboxStop=()=>{collect().forEach(a=>{a.pause();a.removeAttribute('src');a.load();});};
          return true;
        })()
        """;
    private async Task InstallMusicTrackerAsync()
    {
        try { await _web.EvaluateJavaScriptAsync(MusicTracker); }
        catch(Exception ex) when(ex is InvalidOperationException or ObjectDisposedException or global::Java.Lang.IllegalStateException) { }
    }
    internal async Task<bool?> ReadMusicPlaybackAsync()
    {
        if(_page is null) {return false;}
        try
        {
            await InstallMusicTrackerAsync();
            var result=await _web.EvaluateJavaScriptAsync("window.__iboxPlayback?window.__iboxPlayback():null");
            return bool.TryParse(result?.Trim('\"'),out var playing)?playing:null;
        }
        catch(Exception ex) when(ex is InvalidOperationException or ObjectDisposedException or global::Java.Lang.IllegalStateException) {return null;}
    }
    internal async Task ReleaseMusicAsync()
    {
        if(_released) {return;}_released=true;_load?.Cancel();_light.Stop();
        try {await _web.EvaluateJavaScriptAsync("window.__iboxStop&&window.__iboxStop()");}
        catch(Exception ex) when(ex is InvalidOperationException or ObjectDisposedException or global::Java.Lang.IllegalStateException) { }
        if(_web.Handler?.PlatformView is global::Android.Webkit.WebView native) {native.StopLoading();native.LoadUrl("about:blank");}
        _web.Handler?.DisconnectHandler();_load?.Dispose();
    }
    protected override void OnAppearing()
    {
        base.OnAppearing();_s.Ibox.SignInChanged+=OnSignInChanged;if(_page is null) { _ = LoadAsync(); }
    }
    protected override void OnDisappearing()
    {
        if(!Navigation.NavigationStack.Contains(this)) { _load?.Cancel(); }
        _light.Stop();_s.Ibox.SignInChanged-=OnSignInChanged;base.OnDisappearing();
    }
    private void OnSignInChanged(object? sender,EventArgs e)=>MainThread.BeginInvokeOnMainThread(async()=> { if(!_s.Ibox.SignedIn && Navigation.NavigationStack.LastOrDefault()==this) { await LeaveAsync(); } });
    private void ShowError(string message)
    {
        _loading.IsVisible=true;_status.Text=message;_retry.IsVisible=true;_light.Select(Domain.Visuals.SetupSymbol.Later);if(_musicVisible) {_light.Start();}
    }
    private async Task LoadAsync()
    {
        _load?.Cancel();_load?.Dispose();var load=_load=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        _loading.IsVisible=true;_retry.IsVisible=false;_status.Text=Tx("Opening the original mini app…","در حال بازکردن مینی‌اپ اصلی…");if(_musicVisible) {_light.Start();}
        try
        {
            var lang=Localization.L.IsPersian?"fa":"en";
            var page=_music?await MiniAppPages.MusicAsync(_s.Ibox,lang,load.Token):MiniAppPages.Subscription(_s.Ibox,lang);
            load.Token.ThrowIfCancellationRequested();
            if(page is null) { ShowError(Tx("Your music session could not be opened. Try again when the service is available.","ورود به موزیک کامل نشد؛ پس از در دسترس بودن سرویس دوباره تلاش کن."));return; }
            _page=page;_web.Source=new UrlWebViewSource { Url=page.AbsoluteUri };
            _ = WatchNavigationAsync(load);
        }
        catch(OperationCanceledException) { if(!_released && ReferenceEquals(_load,load) && (_hideMusic is not null || Navigation.NavigationStack.Contains(this))) { ShowError(Tx("Loading timed out. Try again.","زمان دریافت تمام شد؛ دوباره تلاش کن.")); } }
        catch(Exception ex) when(ex is ServiceUnreachableException or HttpRequestException or InvalidOperationException)
        { if(ReferenceEquals(_load,load)) { ShowError(Security.SecretRedactor.Redact(ex.Message)); } }
    }
    private async Task WatchNavigationAsync(CancellationTokenSource load)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(45),load.Token);if(ReferenceEquals(_load,load) && _loading.IsVisible) { ShowError(Tx("Loading timed out. Try again.","زمان دریافت تمام شد؛ دوباره تلاش کن.")); } }
        catch(OperationCanceledException) { }
    }
    private void OnNavigating(object? sender,WebNavigatingEventArgs e)
    {
        if(_page is null) { return; }
        var (action,target)=MiniAppPages.Classify(_page,e.Url);if(action==MiniAppAction.None) { return; }e.Cancel=true;
        MainThread.BeginInvokeOnMainThread(async()=>
        {
            try
            {
                if(action==MiniAppAction.OpenOutside && target is not null) { await Launcher.Default.OpenAsync(target); }
                else if(action==MiniAppAction.Close) { await LeaveAsync(); }
                else if(action==MiniAppAction.SignedOut && _music)
                {
                    _s.Ibox.Tokens.Remove(MusicClient.TokenName);
                    if(_reauthTried) { ShowError(Tx("Music sign-in was not accepted. Try again.","موزیک ورود را نپذیرفت؛ دوباره تلاش کن.")); }
                    else { _reauthTried=true;await LoadAsync(); }
                }
                else if(action==MiniAppAction.SignedOut) { await _s.Ibox.Watcher.RefreshAsync(); }
            }
            catch(Exception ex) when(ex is InvalidOperationException or NotSupportedException or ServiceUnreachableException or global::Android.Content.ActivityNotFoundException) { ShowError(Security.SecretRedactor.Redact(ex.Message)); }
        });
    }
}
