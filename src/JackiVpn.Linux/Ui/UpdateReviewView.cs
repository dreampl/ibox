using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using JackiVpn.Infrastructure.Updates;
using static JackiVpn.Linux.Ui.Ui;
namespace JackiVpn.Linux.Ui;
internal sealed class UpdateReviewView : DockPanel
{
    private readonly Shell _shell;
    private readonly LinuxUpdateSession _session;
    private readonly TextBlock _version=T("IBOX",64,FontWeight.SemiBold),_source=Caption(""),_status=Hint("");
    private readonly StackPanel _notes=new() { Spacing=14,Margin=new Thickness(0,18,0,0) };
    private readonly ProgressBar _progress=new() { Minimum=0,Maximum=1,Height=5 };
    private readonly Button _install,_pause,_check,_folder;
    private bool _persian,_shownPersian;
    private AppUpdate? _shownRelease;
    public UpdateReviewView(Shell shell)
    {
        _shell=shell;_session=shell.Services.UpdateSession;_persian=shell.Services.Settings.Current.Ui.Language=="fa";
        var footer=new StackPanel { Spacing=10,Margin=new Thickness(0,20,0,0) };
        footer.Children.Add(Caption("Download  →  Verify  →  Backup  →  Install"));footer.Children.Add(_progress);footer.Children.Add(_status);
        var actions=new WrapPanel { Orientation=Orientation.Horizontal };
        _install=Primary("Download & install",async()=>
        {
            if(_session.IsInstalled) { shell.Restart(); return; }
            if(shell.Services.Updates.Available is { BrowserOnly:true } fallback) { if(!await LinuxLinkLauncher.OpenAsync(new Uri(fallback.Asset.Url))) { _status.Text="Could not open your browser. "+fallback.Asset.Url; } }
            else { await _session.InstallAsync(shell.Lifetime.Token); }
        });
        _pause=Ghost("Pause download",_session.Pause);var later=Ghost("Later",shell.CloseDrawer);
        foreach(var button in new[]{_install,_pause,later}) { button.Margin=new Thickness(0,0,8,8);actions.Children.Add(button); }
        footer.Children.Add(actions);DockPanel.SetDock(footer,Dock.Bottom);Children.Add(footer);
        var content=new StackPanel { Spacing=14 };content.Children.Add(_version);content.Children.Add(_source);
        var languages=new StackPanel { Orientation=Orientation.Horizontal,Spacing=8 };languages.Children.Add(Ghost("فارسی",()=>{_persian=true;Render();}));languages.Children.Add(Ghost("English",()=>{_persian=false;Render();}));content.Children.Add(languages);content.Children.Add(_notes);
        _check=Ghost("Check for updates",async()=>await _session.CheckAsync(shell.Lifetime.Token));content.Children.Add(_check);
        _folder=Ghost("Open download folder",()=>_=LinuxLinkLauncher.OpenAsync(new Uri(Path.Combine(shell.Services.DataDir,"updates"))));content.Children.Add(_folder);
        content.Children.Add(Caption("Your settings, accounts and subscriptions stay in their data folder. A local backup is created before installation. System approval may be required."));
        Children.Add(new ScrollViewer { Content=content,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        _status.TextWrapping=TextWrapping.Wrap;
        _session.Changed+=OnChanged;shell.Services.Updates.Changed+=OnChanged;
        DetachedFromVisualTree+=(_,_)=>{_session.Changed-=OnChanged;shell.Services.Updates.Changed-=OnChanged;};Render();
    }
    private void OnChanged(object? sender,EventArgs args)=>Dispatcher.UIThread.Post(Render);
    private void Render()
    {
        var monitor=_shell.Services.Updates;var release=monitor.Available;
        _version.Text=release?.VersionText??monitor.CurrentVersion.ToString(3);
        _source.Text=release is null?"Installed version · "+monitor.CurrentVersion.ToString(3):monitor.CurrentVersion.ToString(3)+" → "+release.VersionText+" · "+release.SourceName+(release.BrowserOnly?"":" · "+(release.Asset.Size/1048576d).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" MB");
        _status.Text=_session.DisplayStatus;
        _install.IsEnabled=release is not null&&!_session.IsBusy&&!_session.IsChecking;_pause.IsEnabled=_session.CanPause;_check.IsEnabled=!_session.IsBusy&&!_session.IsChecking;_folder.IsVisible=_session.DownloadedFile is not null;_progress.Value=_session.Progress;
        _install.Content=_session.IsInstalled?(_persian?"اجرای دوبارهٔ IBOX":"Restart IBOX"):release?.BrowserOnly==true?(_persian?"دانلود از GitHub":"Download from GitHub"):release?.Asset.Url.EndsWith(".tar.gz",StringComparison.OrdinalIgnoreCase)==true?(_persian?"دریافت نسخهٔ پرتابل":"Download portable update"):(_persian?"دانلود و نصب":"Download & install");
        if(ReferenceEquals(release,_shownRelease) && _shownPersian==_persian && _notes.Children.Count>0) { return; }
        _shownRelease=release;_shownPersian=_persian;
        _notes.Children.Clear();_notes.FlowDirection=_persian?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
        _notes.Children.Add(T(_persian?"تازه‌های این نسخه":"What changed",23,FontWeight.SemiBold));
        foreach(var line in ReleaseNotes.Items(release?.Notes(_persian))) { var text=T(line,14);text.LineHeight=24;_notes.Children.Add(text); }
        if(release is null) { _notes.Children.Add(Caption(_persian?"پس از پیدا شدن نسخهٔ جدید، تغییرات آن اینجا نمایش داده می‌شود.":"Release notes appear here when a newer version is available.")); }
    }
}
