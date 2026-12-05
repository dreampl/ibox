namespace JackiVpn.Domain.Visuals;

public sealed class MusicPageRetention
{
    public static TimeSpan IdleTimeout { get; }=TimeSpan.FromMinutes(1);
    public bool Visible { get; private set; }
    public bool? Playing { get; private set; }
    private DateTimeOffset? _idleSince;
    public void Reset() { Visible=false;Playing=null;_idleSince=null; }
    public void Show() { Visible=true;_idleSince=null; }
    public void Hide(DateTimeOffset now) { Visible=false;_idleSince=Playing==false?now:null; }
    public void Playback(bool? playing,DateTimeOffset now)
    {
        Playing=playing;
        if(Visible || playing!=false) { _idleSince=null; }
        else { _idleSince??=now; }
    }
    public bool ShouldRelease(DateTimeOffset now)=>!Visible && Playing==false && _idleSince is { } since && now-since>=IdleTimeout;
}
