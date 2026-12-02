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
        var values=light ? new Dictionary<string,string> { ["Bg"]="#F2F3F5",["BgTop"]="#F7F8FA",["Surface"]="#FFFFFF",["Surface2"]="#E9EDF2",["Surface3"]="#E0E5EB",["Text"]="#171B23",["Text2"]="#475569",["Text3"]="#5D6B80",["Divider"]="#D7DDE5" }
            : new Dictionary<string,string> { ["Bg"]="#141517",["BgTop"]="#191A1D",["Surface"]="#202124",["Surface2"]="#2A2B30",["Surface3"]="#34353B",["Text"]="#F1F5F9",["Text2"]="#A6AFBE",["Text3"]="#8A95A5",["Divider"]="#3A3C43" };
        var accents=light ? new Dictionary<string,string> { ["Primary2"]="#1D4ED8",["Teal"]="#15803D",["Teal2"]="#047857",["Gaming"]="#BE185D",["Streaming"]="#0369A1",["Eco"]="#166534",["Work"]="#1D4ED8",["Warn"]="#92400E",["Danger"]="#B91C1C" }
            : new Dictionary<string,string> { ["Primary2"]="#60A5FA",["Teal"]="#22C55E",["Teal2"]="#10B981",["Gaming"]="#F43F7A",["Streaming"]="#38BDF8",["Eco"]="#86EFAC",["Work"]="#60A5FA",["Warn"]="#F59E0B",["Danger"]="#EF4444" };
        foreach(var pair in accents) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); }
        foreach(var (brush,key) in new[] { ("PrimaryGradient","Primary2"),("AccentGradient","Primary2"),("AccentGradientH","Primary2"),("TealGradient","Teal"),("GamingGradient","Gaming"),("EcoGradient","Eco"),("WorkGradient","Work"),("StreamingGradient","Streaming") })
            app.Resources[brush]=new SolidColorBrush((Color)app.Resources[key]);
        app.Resources["Success"]=app.Resources["Teal"];app.Resources["Warning"]=app.Resources["Warn"];app.Resources["Accent"]=app.Resources["Primary2"];
        foreach(var pair in values) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); app.Resources[pair.Key+"Brush"]=new SolidColorBrush(Color.FromArgb(pair.Value)); }
        app.Resources["Stroke"]=Colors.Transparent;
        foreach(var (alias,key) in new[] { ("Window","Bg"),("Sidebar","BgTop"),("Card","Surface"),("Input","Surface2"),("TextSecondary","Text2"),("TextMuted","Text3") }) { app.Resources[alias]=app.Resources[key]; }
        app.Resources["PageGradient"]=new SolidColorBrush(Color.FromArgb(values["Bg"]));
        app.Resources["BottomScrim"]=new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromArgb(values["Bg"]),1) },new Point(0,0),new Point(0,1));
        _choice=theme;_wasLight=light;_lastApp=app;
        Changed?.Invoke(null,EventArgs.Empty);
        }
        finally { _applying=false; }
    }
}
