using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using JackiVpn.Infrastructure.Updates;
using System.Diagnostics;
using static JackiVpn.Linux.Ui.Ui;
namespace JackiVpn.Linux.Ui;
internal sealed class UpdateReviewView : StackPanel
{
    private readonly Shell _shell;
    private readonly StackPanel _notes = new() { Spacing=12 };
    private readonly TextBlock _status = Hint("");
    private readonly ProgressBar _progress = new() { Minimum=0,Maximum=1,Height=5 };
    private CancellationTokenSource? _download;
    private bool _persian;
    private readonly Button _install;
    public UpdateReviewView(Shell shell)
    {
        _shell=shell; Spacing=20; _persian=shell.Services.Settings.Current.Ui.Language=="fa";
        var release=shell.Services.Updates.Available;
        Children.Add(T("IBOX / RELEASE NOTES",12,color:Text2)); Children.Add(T(release?.VersionText??"IBOX",60,FontWeight.Bold));
        Children.Add(Hint(release is null ? "Check for a newer release." : $"{shell.Services.Updates.CurrentVersion.ToString(3)} → {release.VersionText} · {release.SourceName}"));
        var languages=new StackPanel { Orientation=Orientation.Horizontal,Spacing=8 };
        languages.Children.Add(Ghost("فارسی",()=>{ _persian=true; Render(); })); languages.Children.Add(Ghost("English",()=>{ _persian=false; Render(); })); Children.Add(languages); Children.Add(_notes);
        Children.Add(Hint("Download  →  Verify  →  Backup  →  Install")); Children.Add(_progress); Children.Add(_status);
        _install=Primary("Download & install",()=>_=Install()); Children.Add(_install);
        Children.Add(Ghost("Pause download",()=>_download?.Cancel()));
        Children.Add(Ghost("Check for updates",async ()=>{ await shell.Services.Updates.CheckNowAsync(shell.Lifetime.Token); shell.ShowDrawer("IBOX releases",new UpdateReviewView(shell)); }));
        Children.Add(Hint("Your subscriptions and settings stay in place. IBOX makes a local backup before installation. GitHub fallback opens a browser download.")); Render();
    }
    private void Render()
    {
        _notes.Children.Clear(); var release=_shell.Services.Updates.Available; _install.IsEnabled=release is not null;
        _install.Content=release?.BrowserOnly==true?(_persian?"دانلود از GitHub":"Download from GitHub"):(_persian?"دانلود و نصب":"Download & install");
        _notes.FlowDirection=_persian?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
        foreach(var line in ReleaseNotes.Items(release?.Notes(_persian))) { var text=T(line,14); text.TextWrapping=TextWrapping.Wrap; _notes.Children.Add(Card(text)); }
        if(_notes.Children.Count==0) { _notes.Children.Add(Hint(_persian?"توضیحات این نسخه هنوز منتشر نشده است.":"Release notes have not been published yet.")); }
    }
    private async Task Install()
    {
        if(_shell.Services.Updates.Available is not {} release || _download is not null) { return; }
        try
        {
            if(release.BrowserOnly) { Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList={release.Asset.Url},UseShellExecute=false }); return; }
            _download=CancellationTokenSource.CreateLinkedTokenSource(_shell.Lifetime.Token); _install.IsEnabled=false;
            var folder=Path.Combine(_shell.Services.DataDir,"updates"); _status.Text="Downloading and verifying…";
            var file=await _shell.Services.Updates.Service.DownloadAsync(release,folder,new Progress<double>(p=>_progress.Value=p),_download.Token);
            _status.Text="Backing up your data…";
            await UpdateDataBackup.CreateAsync(_shell.Services.DataDir,folder,_download.Token);
            if(file.EndsWith(".deb",StringComparison.OrdinalIgnoreCase))
            {
                await _shell.Services.Orchestrator.DisconnectAsync();
                var start=new ProcessStartInfo("pkexec") { UseShellExecute=false,ArgumentList={"apt-get","--yes","--no-remove","install",file} };
                using var install=Process.Start(start)??throw new IOException("Could not start the package installer."); await install.WaitForExitAsync(_shell.Lifetime.Token);
                _status.Text=install.ExitCode==0?"Update installed. Restart IBOX to use it.":"Installation was cancelled or failed. Your existing app and data remain available.";
            }
            else { Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList={folder},UseShellExecute=false }); _status.Text="Verified portable archive is ready. Close IBOX and extract it over the app folder; keep your data folder."; }
        }
        catch(Exception ex) when(ex is AppUpdateException or IOException or OperationCanceledException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { _status.Text=ex is OperationCanceledException?"Download paused. Click again to resume.":Security.SecretRedactor.Redact(ex.Message); }
        finally { _download?.Dispose(); _download=null; _install.IsEnabled=true; }
    }
}
