using JackiVpn.Domain.Visuals;
using JackiVpn.Mobile.Pages;
using JackiVpn.Mobile.Platforms.Android;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Controls;

public sealed class MusicOverlay : Grid
{
    private readonly MobileServices _services;
    private readonly MusicPageRetention _retention=new();
    private readonly IDispatcherTimer _timer;
    private MiniAppPage? _session;
    private long? _user;
    private bool _reading,_notifying;
    public static MusicOverlay? Current { get; private set; }
    public bool IsOpen=>_session is not null && _retention.Visible;
    public MusicOverlay(MobileServices services)
    {
        _services=services;Current=this;Opacity=0;InputTransparent=true;CascadeInputTransparent=true;
        _timer=Dispatcher.CreateTimer();_timer.Interval=TimeSpan.FromSeconds(1);_timer.Tick+=async(_,_)=>await ReadPlaybackAsync();
        services.Ibox.SignInChanged+=(_,_)=>MainThread.BeginInvokeOnMainThread(async()=> { if(_session is not null && (!services.Ibox.SignedIn || _user!=services.Ibox.User?.Id)) { await ReleaseAsync(); } });
        HandlerChanged+=(_,_)=>SetAccessibility();
    }
    public async Task OpenAsync()
    {
        if(FocusOverlay.Current is { IsOpen:true } focus) { await focus.CloseForNavigationAsync(); }
        if(_session is null)
        {
            _retention.Reset();
            _user=_services.Ibox.User?.Id;
            _session=new MiniAppPage(_services,true);
            Children.Add(_session.MountMusic(Hide,()=>_ = ReleaseAsync()));
        }
        _retention.Show();Opacity=1;InputTransparent=false;SetAccessibility();
        _session.SetMusicVisible(true);_timer.Start();
        await _session.ActivateMusicAsync();
    }
    public void Hide()
    {
        if(!IsOpen) { return; }
        _retention.Hide(DateTimeOffset.UtcNow);Opacity=0;InputTransparent=true;SetAccessibility();_session?.SetMusicVisible(false);
    }
    private void SetAccessibility()
    {
        if(Handler?.PlatformView is global::Android.Views.View native) { native.ImportantForAccessibility=IsOpen?global::Android.Views.ImportantForAccessibility.Auto:global::Android.Views.ImportantForAccessibility.NoHideDescendants; }
    }
    private async Task ReadPlaybackAsync()
    {
        if(_reading || _session is not { } session) { return; }_reading=true;
        try
        {
            var playing=await session.ReadMusicPlaybackAsync();
            if(!ReferenceEquals(_session,session)) { return; }
            _retention.Playback(playing,DateTimeOffset.UtcNow);
            if(playing is { } known && known!=_notifying)
            {
                try { MusicPlaybackService.Set(_services.Context,known);_notifying=known; }
                catch(Exception ex) when(ex is global::Java.Lang.IllegalStateException or global::Java.Lang.SecurityException) { }
            }
            if(_retention.ShouldRelease(DateTimeOffset.UtcNow)) { await ReleaseAsync(); }
        }
        finally { _reading=false; }
    }
    public async Task ReleaseAsync()
    {
        if(_session is not { } session) { return; }
        var oldContent=Children.ToArray();
        _session=null;_timer.Stop();_retention.Reset();Opacity=0;InputTransparent=true;SetAccessibility();
        MusicPlaybackService.Set(_services.Context,false);_notifying=false;
        await session.ReleaseMusicAsync();foreach(var view in oldContent) {Children.Remove(view);}
    }
}
