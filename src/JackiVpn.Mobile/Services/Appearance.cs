using Theme = JackiVpn.Domain.Settings.AppTheme;
namespace JackiVpn.Mobile.Services;
internal static class Appearance
{
    public static event EventHandler? Changed;
    public static void Apply(Theme theme)
    {
        var app=Microsoft.Maui.Controls.Application.Current; if(app is null) { return; }
        var light=theme==Theme.Light || theme==Theme.System && app.RequestedTheme==AppTheme.Light;
        app.UserAppTheme=theme==Theme.System?AppTheme.Unspecified:light?AppTheme.Light:AppTheme.Dark;
        var values=light ? new Dictionary<string,string> { ["Bg"]="#F2F3F5",["BgTop"]="#F7F8FA",["Surface"]="#FFFFFF",["Surface2"]="#E9EDF2",["Surface3"]="#E0E5EB",["Text"]="#171B23",["Text2"]="#475569",["Text3"]="#5D6B80",["Divider"]="#D7DDE5" }
            : new Dictionary<string,string> { ["Bg"]="#141517",["BgTop"]="#191A1D",["Surface"]="#202124",["Surface2"]="#2A2B30",["Surface3"]="#34353B",["Text"]="#F1F5F9",["Text2"]="#A6AFBE",["Text3"]="#8A95A5",["Divider"]="#3A3C43" };
        foreach(var pair in values) { app.Resources[pair.Key]=Color.FromArgb(pair.Value); }
        foreach(var (alias,key) in new[] { ("Window","Bg"),("Sidebar","BgTop"),("Card","Surface"),("Input","Surface2"),("TextSecondary","Text2"),("TextMuted","Text3") }) { app.Resources[alias]=app.Resources[key]; }
        app.Resources["PageGradient"]=new SolidColorBrush(Color.FromArgb(values["Bg"]));
        app.Resources["BottomScrim"]=new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromArgb(values["Bg"]),1) },new Point(0,0),new Point(0,1));
        Changed?.Invoke(null,EventArgs.Empty);
    }
}
