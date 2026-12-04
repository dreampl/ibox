using Theme = JackiVpn.Domain.Settings.AppTheme;
namespace JackiVpn.Mobile.Services;
internal static class Appearance
{
    public static event EventHandler? Changed;
    private static bool _applying;
    private static Theme? _choice;
    private static bool _wasLight;
    private static Microsoft.Maui.Controls.Application? _lastApp;
    public static void Apply(Theme theme)
    {
        var app=Microsoft.Maui.Controls.Application.Current; if(app is null) { return; }
        if (_applying) { return; }
        _applying = true;
        try
        {
        app.UserAppTheme=theme==Theme.System?AppTheme.Unspecified:theme==Theme.Light?AppTheme.Light:AppTheme.Dark;
        var light=app.RequestedTheme==AppTheme.Light;
        if (ReferenceEquals(app,_lastApp) && _choice==theme && _wasLight==light) { return; }
        var values=light ? new Dictionary<string,string> { ["Bg"]="#ECEEF1",["BgTop"]="#F4F5F7",["Surface"]="#FFFFFF",["Surface2"]="#F0F2F5",["Surface3"]="#E0E5EB",["Text"]="#121417",["Text2"]="#59636F",["Text3"]="#626D79",["Divider"]="#DCE1E6",["NavSurface"]="#FFFFFF",["PrimarySoft"]="#E0F1FE",["TealSoft"]="#DDF4EF",["DangerSoft"]="#FDE9EE",["Download"]="#C74260",["Upload"]="#8051C6" }
            : new Dictionary<string,string> { ["Bg"]="#0E1011",["BgTop"]="#141719",["Surface"]="#1A1D20",["Surface2"]="#23272B",["Surface3"]="#30383D",["Text"]="#F1F3F4",["Text2"]="#B1BBC5",["Text3"]="#99A6B3",["Divider"]="#353D44",["NavSurface"]="#1A1D20",["PrimarySoft"]="#183D5C",["TealSoft"]="#123C38",["DangerSoft"]="#462A35",["Download"]="#FF8EA5",["Upload"]="#C3A0FF" };
        var accents=light ? new Dictionary<string,string> { ["Primary2"]="#0078B8",["Teal"]="#087D6D",["Teal2"]="#087D6D",["Gaming"]="#BE185D",["Streaming"]="#0369A1",["Eco"]="#166534",["Work"]="#0078B8",["Warn"]="#92400E",["Danger"]="#B91C1C" }
            : new Dictionary<string,string> { ["Primary2"]="#60A5FA",["Teal"]="#22C55E",["Teal2"]="#10B981",["Gaming"]="#F43F7A",["Streaming"]="#38BDF8",["Eco"]="#86EFAC",["Work"]="#60A5FA",["Warn"]="#F59E0B",["Danger"]="#EF4444" };
        foreach(var pair in accents) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); }
        app.Resources["PrimaryColor"]=app.Resources["Primary2"];
        foreach(var (brush,key) in new[] { ("PrimaryGradient","Primary2"),("AccentGradient","Primary2"),("AccentGradientH","Primary2"),("TealGradient","Teal"),("GamingGradient","Gaming"),("EcoGradient","Eco"),("WorkGradient","Work"),("StreamingGradient","Streaming") })
            app.Resources[brush]=new SolidColorBrush((Color)app.Resources[key]);
        app.Resources["Success"]=app.Resources["Teal"];app.Resources["Warning"]=app.Resources["Warn"];app.Resources["Accent"]=app.Resources["Primary2"];
        foreach(var pair in values) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); app.Resources[pair.Key+"Brush"]=new SolidColorBrush(Color.FromArgb(pair.Value)); }
        app.Resources["DownloadSoft"]=Color.FromArgb(light?"#FDE6ED":"#3C2635");
        app.Resources["UploadSoft"]=Color.FromArgb(light?"#EEE6FC":"#302C49");
        app.Resources["Stroke"]=Colors.Transparent;
        foreach(var (alias,key) in new[] { ("Window","Bg"),("Sidebar","BgTop"),("Input","Surface2"),("TextSecondary","Text2"),("TextMuted","Text3") }) { app.Resources[alias]=app.Resources[key]; }
        app.Resources["Border"]=app.Resources["Stroke"];app.Resources["AccentSoft"]=app.Resources["PrimarySoft"];
        app.Resources["PageGradient"]=new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb(values["BgTop"]),0),new(Color.FromArgb(values["Bg"]),1) },new Point(0,0),new Point(1,1));
        app.Resources["BottomScrim"]=new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromArgb(values["Bg"]),1) },new Point(0,0),new Point(0,1));
        _choice=theme;_wasLight=light;_lastApp=app;
        Changed?.Invoke(null,EventArgs.Empty);
        }
        finally { _applying=false; }
    }
}
