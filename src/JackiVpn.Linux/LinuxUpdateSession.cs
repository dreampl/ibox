using System.Diagnostics;
using JackiVpn.Infrastructure.Updates;
namespace JackiVpn.Linux;
public sealed class LinuxUpdateSession(UpdateMonitor monitor,string dataDirectory,Func<Task> disconnect,Func<string,CancellationToken,Task<int>> installer)
{
    private CancellationTokenSource? _download;
    public bool IsBusy=>_download is not null;
    public bool IsChecking { get; private set; }
    public bool HasTransfer { get; private set; }
    public bool IsInstalled { get; private set; }
    private bool _canPause;
    public bool CanPause=>IsBusy && _canPause;
    public string DisplayStatus => IsBusy || IsChecking || HasTransfer ? Status : monitor.LastError ?? (monitor.LastCheckUtc is null ? "Select Check for updates." : monitor.Available is {} update ? "IBOX "+update.VersionText+" is available from "+update.SourceName+"." : "No newer version is published for this device. Installed: "+monitor.CurrentVersion.ToString(3)+".");
    public double Progress { get; private set; }
    public string Status { get; private set; }="";
    public string? DownloadedFile { get; private set; }
    public event EventHandler? Changed;
    private void Notify()=>Changed?.Invoke(this,EventArgs.Empty);
    public async Task CheckAsync(CancellationToken ct)
    {
        if(IsChecking || IsBusy) { return; }
        IsChecking=true; Status="Checking the relay and GitHub…"; Notify();
        try { var release=await monitor.CheckNowAsync(ct); Status=monitor.LastError??(release is null?"No newer version is published for this device. Installed: "+monitor.CurrentVersion.ToString(3)+".":"IBOX "+release.VersionText+" is available from "+release.SourceName+"."); }
        catch(OperationCanceledException) { Status="Update check cancelled."; }
        finally { IsChecking=false;Notify(); }
    }
    public void Pause() { if(CanPause) { _download?.Cancel(); } }
    public async Task InstallAsync(CancellationToken lifetime)
    {
        if(IsBusy || monitor.Available is not {} release || release.BrowserOnly) { return; }
        using var request=CancellationTokenSource.CreateLinkedTokenSource(lifetime); _download=request;HasTransfer=true;_canPause=true;Progress=0;Status="Downloading and verifying…";Notify();
        try
        {
            var directory=Path.Combine(dataDirectory,"updates");
            var progress=new Progress<double>(value=>{ if(value-Progress>=0.005 || value>=1) { Progress=value;Notify(); } });
            DownloadedFile=await monitor.Service.DownloadAsync(release,directory,progress,request.Token);
            _canPause=false;Progress=1; Status="Backing up your data…";Notify();
            await Task.Run(()=>UpdateDataBackup.CreateAsync(dataDirectory,directory,request.Token),request.Token);
            if(DownloadedFile.EndsWith(".deb",StringComparison.OrdinalIgnoreCase))
            {
                await disconnect(); Status="Confirm installation in the system prompt…";Notify();
                var result=await installer(DownloadedFile,request.Token);
                IsInstalled=result==0;
                Status=result==0?"Update installed. Close and reopen IBOX to use it.":"Installation did not finish. Your downloaded file is kept; open the download folder to retry.";
            }
            else { Status="Portable update verified. Close IBOX, extract the archive into the app folder and reopen it. Your data folder stays in place."; }
        }
        catch(Exception ex) when(ex is AppUpdateException or IOException or OperationCanceledException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { Status=ex is OperationCanceledException?"Download paused. Select Download to resume.":Security.SecretRedactor.Redact(ex.Message); }
        finally { _canPause=false;_download=null;Notify(); }
    }
    public static string Platform(string appDirectory,bool debInstalled) => debInstalled && appDirectory.Replace('\\','/').TrimEnd('/')=="/opt/jackivpn"?"linux":"linux-tar";
    public static async Task<int> InstallDebAsync(string file,CancellationToken ct)
    {
        var pkexec=new[]{"/usr/bin/pkexec","/bin/pkexec"}.FirstOrDefault(File.Exists)??throw new IOException("System installation needs pkexec. The verified package is saved in the download folder for manual installation.");
        var apt=new[]{"/usr/bin/apt-get","/bin/apt-get"}.FirstOrDefault(File.Exists)??throw new IOException("This system has no apt installer. Use the portable Linux archive.");
        var start=new ProcessStartInfo(pkexec) { UseShellExecute=false,ArgumentList={apt,"--yes","--no-remove","-o","Dpkg::Options::=--force-confold","install",Path.GetFullPath(file)},RedirectStandardOutput=true,RedirectStandardError=true };
        using var process=Process.Start(start)??throw new IOException("Could not open the system installer.");
        var output=Drain(process.StandardOutput);var error=Drain(process.StandardError);await process.WaitForExitAsync(ct);await Task.WhenAll(output,error);return process.ExitCode;
    }
    private static async Task Drain(StreamReader reader) { var buffer=new char[4096];while(await reader.ReadAsync(buffer)>0) { } }
}
