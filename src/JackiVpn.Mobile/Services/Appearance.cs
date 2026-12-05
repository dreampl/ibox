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
        var values=light ? new Dictionary<string,string> { ["Bg"]="#F2F5FA",["BgTop"]="#F8FAFD",["Surface"]="#FFFFFF",["Surface2"]="#EDF2F8",["Surface3"]="#DFE7F1",["Text"]="#172032",["Text2"]="#536176",["Text3"]="#637087",["Divider"]="#E1E7F0",["NavSurface"]="#FFFFFF",["PrimarySoft"]="#E6EEFC",["TealSoft"]="#DDF4EF",["DangerSoft"]="#FDE9EE",["Download"]="#1769DA",["Upload"]="#536D96" }
            : new Dictionary<string,string> { ["Bg"]="#11151C",["BgTop"]="#161D27",["Surface"]="#1B2431",["Surface2"]="#242F3F",["Surface3"]="#334157",["Text"]="#F2F6FC",["Text2"]="#B5C3D8",["Text3"]="#9DACBF",["Divider"]="#344156",["NavSurface"]="#1B2431",["PrimarySoft"]="#213F67",["TealSoft"]="#123C38",["DangerSoft"]="#462A35",["Download"]="#88B8FF",["Upload"]="#B5C3D8" };
        var accents=light ? new Dictionary<string,string> { ["Primary2"]="#1769DA",["Teal"]="#087D6D",["Teal2"]="#087D6D",["Gaming"]="#BE185D",["Streaming"]="#0369A1",["Eco"]="#166534",["Work"]="#1769DA",["Warn"]="#92400E",["Danger"]="#B91C1C" }
            : new Dictionary<string,string> { ["Primary2"]="#60A5FA",["Teal"]="#22C55E",["Teal2"]="#10B981",["Gaming"]="#F43F7A",["Streaming"]="#38BDF8",["Eco"]="#86EFAC",["Work"]="#60A5FA",["Warn"]="#F59E0B",["Danger"]="#EF4444" };
        foreach(var pair in accents) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); }
        app.Resources["PrimaryColor"]=app.Resources["Primary2"];
        foreach(var (brush,key) in new[] { ("PrimaryGradient","Primary2"),("AccentGradient","Primary2"),("AccentGradientH","Primary2"),("TealGradient","Teal"),("GamingGradient","Gaming"),("EcoGradient","Eco"),("WorkGradient","Work"),("StreamingGradient","Streaming") })
            app.Resources[brush]=new SolidColorBrush((Color)app.Resources[key]);
        app.Resources["Success"]=app.Resources["Teal"];app.Resources["Warning"]=app.Resources["Warn"];app.Resources["Accent"]=app.Resources["Primary2"];
        foreach(var pair in values) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); app.Resources[pair.Key+"Brush"]=new SolidColorBrush(Color.FromArgb(pair.Value)); }
        app.Resources["DownloadSoft"]=app.Resources["UploadSoft"]=app.Resources["PrimarySoft"];
        app.Resources["Stroke"]=Color.FromArgb(light?"#E4EAF3":"#314056");
        foreach(var (alias,key) in new[] { ("Window","Bg"),("Sidebar","BgTop"),("Input","Surface2"),("TextSecondary","Text2"),("TextMuted","Text3") }) { app.Resources[alias]=app.Resources[key]; }
        app.Resources["Border"]=app.Resources["Stroke"];app.Resources["AccentSoft"]=app.Resources["PrimarySoft"];
        app.Resources["PageGradient"]=new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb(values["BgTop"]),0),new(Color.FromArgb(values["Bg"]),1) },new Point(0,0),new Point(1,1));
        app.Resources["HeroSurface"]=new LinearGradientBrush(new GradientStopCollection {new(Color.FromArgb(light?"#F0F5FF":"#1A2D48"),0),new(Color.FromArgb(light?"#E4EEFC":"#203853"),1)},new Point(0,0),new Point(1,1));
        app.Resources["BottomScrim"]=new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromArgb(values["Bg"]),1) },new Point(0,0),new Point(0,1));
        _choice=theme;_wasLight=light;_lastApp=app;
        Changed?.Invoke(null,EventArgs.Empty);
        }
        finally { _applying=false; }
    }
}
