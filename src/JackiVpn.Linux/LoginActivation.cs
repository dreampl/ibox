using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace JackiVpn.Linux;

internal static class LoginActivation
{
    private static string Name=>"ibox-wake-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Environment.UserName+Environment.GetEnvironmentVariable("JACKIVPN_DATA_ROOT"))))[..20];
    public static async Task<bool> TryWakeAsync()
    {
        try
        {
            using var pipe=new NamedPipeClientStream(".",Name,PipeDirection.Out,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(1));await pipe.ConnectAsync(stop.Token);await pipe.WriteAsync(new byte[]{1},stop.Token);return true;
        }
        catch(Exception ex) when(ex is IOException or OperationCanceledException or UnauthorizedAccessException) {return false;}
    }
    public static async Task ListenAsync(Action activate,CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe=new NamedPipeServerStream(Name,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct);using var read=CancellationTokenSource.CreateLinkedTokenSource(ct);read.CancelAfter(TimeSpan.FromSeconds(1));
                var input=new byte[1];if(await pipe.ReadAsync(input,read.Token)==1 && input[0]==1) {activate();}
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested) {return;}
            catch(Exception ex) when(ex is IOException or OperationCanceledException) {await Task.Delay(250,ct);}
        }
    }
}
