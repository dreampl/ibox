using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Services;
using JackiVpn.Mobile.ViewModels;
using JackiVpn.Infrastructure.Updates;
namespace JackiVpn.Mobile.Pages;
internal sealed class ReleasePage : ContentPage
{
    public ReleasePage(MobileServices services,SettingsViewModel vm)
    {
        Title=L.IsPersian?"تازه‌های IBOX":"IBOX releases"; BackgroundColor=Rtl.Res("Bg"); BindingContext=vm;
        var release=services.Updates.Available;
        var notes=new VerticalStackLayout { Spacing=14 }; bool fa=L.IsPersian;
        void Render()
        {
            notes.Clear(); notes.FlowDirection=fa?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            notes.Add(new Label { Text=fa?"تازه‌های این نسخه":"What changed",FontSize=22,FontFamily="OpenSansSemibold",TextColor=Rtl.Res("Text") });
            foreach(var line in ReleaseNotes.Items(release?.Notes(fa))) { notes.Add(new Border { BackgroundColor=Rtl.Res("Surface2"),StrokeThickness=0,Padding=16,StrokeShape=new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius=16 },Content=new Label { Text=line,FontSize=14,TextColor=Rtl.Res("Text") } }); }
            if(notes.Count==1) { notes.Add(new Label { Text=fa?"توضیحی منتشر نشده است.":"No release notes were published.",TextColor=Rtl.Res("Text2") }); }
        }
        var languages=new HorizontalStackLayout { Spacing=8 }; var persian=new Button { Text="فارسی" };persian.Clicked+=(_,_)=>{ fa=true;Render(); }; var english=new Button { Text="English" };english.Clicked+=(_,_)=>{ fa=false;Render(); }; languages.Add(persian);languages.Add(english);
        var install=new Button { Text=release?.BrowserOnly==true?(fa?"دانلود از GitHub":"Download from GitHub"):L.Get("Upd_Install"),Command=vm.InstallUpdateCommand };
        var progress=new ProgressBar();progress.SetBinding(ProgressBar.ProgressProperty,nameof(vm.UpdateProgress));
        var status=new Label { TextColor=Rtl.Res("Text2") };status.SetBinding(Label.TextProperty,nameof(vm.UpdateStatus));
        var close=new Button { Text=fa?"بستن":"Close" };close.Clicked+=async(_,_)=>await Navigation.PopModalAsync();
        Content=new ScrollView { Content=new VerticalStackLayout { Padding=24,Spacing=20,Children={new Label { Text="IBOX / RELEASE",TextColor=Rtl.Res("Text2") },new Label { Text=release?.VersionText??"IBOX",FontSize=54,FontFamily="OpenSansSemibold",TextColor=Rtl.Res("Text") },new Label { Text=release?.SourceName,TextColor=Rtl.Res("Text2") },languages,notes,new Label { Text=fa?"دانلود ← بررسی ← پشتیبان ← نصب":"Download → Verify → Backup → Install",TextColor=Rtl.Res("Text2") },progress,status,install,close} } }; Render();
    }
}
