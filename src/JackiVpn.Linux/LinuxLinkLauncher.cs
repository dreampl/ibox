using System.Diagnostics;
namespace JackiVpn.Linux;
internal static class LinuxLinkLauncher
{
    public static async Task<bool> OpenAsync(Uri primary,Uri? fallback=null,CancellationToken ct=default)
    {
        foreach(var uri in fallback is null?new[]{primary}:new[]{primary,fallback})
        {
            try
            {
                using var process=Process.Start(new ProcessStartInfo("xdg-open") { UseShellExecute=false,ArgumentList={uri.AbsoluteUri} });
                if(process is null) { continue; }
                try { await process.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(5),ct); }
                catch(TimeoutException) { return true; }
                if(process.ExitCode==0) { return true; }
            }
            catch(System.ComponentModel.Win32Exception) { }
        }
        return false;
    }
}
