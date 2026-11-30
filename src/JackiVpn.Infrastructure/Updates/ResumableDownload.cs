using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace JackiVpn.Infrastructure.Updates;

public sealed partial class AppUpdateService
{
    private readonly SemaphoreSlim _downloadGate=new(1,1);
    private async Task<string> DownloadResumableAsync(AppUpdate update,string directory,IProgress<double>? progress,CancellationToken ct)
    {
        if(update.BrowserOnly) { throw new AppUpdateException("GitHub fallback downloads must be opened in the browser."); }
        ValidateUrl(update.Asset.Url);
        if(update.Asset.Size<=0 || update.Asset.Size>MaxInstallerBytes || update.Asset.Sha256.Length!=64) { throw new AppUpdateException("Invalid signed download metadata.") { IntegrityFailure=true }; }
        await _downloadGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(directory);
            var name=Path.GetFileName(new Uri(update.Asset.Url).AbsolutePath);
            if(string.IsNullOrEmpty(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0) { throw new AppUpdateException("Invalid installer file name."); }
            var target=Path.Combine(directory,name); var partial=target+".part";
            if(File.Exists(target) && new FileInfo(target).Length==update.Asset.Size)
            {
                await using var cached=File.OpenRead(target);
                if(Convert.ToHexStringLower(await SHA256.HashDataAsync(cached,ct).ConfigureAwait(false)).Equals(update.Asset.Sha256,StringComparison.OrdinalIgnoreCase)) { progress?.Report(1); return target; }
            }
            var offset=File.Exists(partial)?new FileInfo(partial).Length:0;
            if(offset>update.Asset.Size) { TryDelete(partial); offset=0; }
            if(offset==update.Asset.Size)
            {
                await using var complete=File.OpenRead(partial);
                var matches=Convert.ToHexStringLower(await SHA256.HashDataAsync(complete,ct).ConfigureAwait(false)).Equals(update.Asset.Sha256,StringComparison.OrdinalIgnoreCase);
                await complete.DisposeAsync();
                if(matches) { File.Move(partial,target,true); progress?.Report(1); return target; }
                TryDelete(partial); offset=0;
            }
            using var idle=CancellationTokenSource.CreateLinkedTokenSource(ct); idle.CancelAfter(TimeSpan.FromSeconds(45));
            using var request=new HttpRequestMessage(HttpMethod.Get,update.Asset.Url);
            if(offset>0) { request.Headers.Range=new RangeHeaderValue(offset,null); }
            using var response=await _http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,idle.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode(); ValidateUrl(response.RequestMessage?.RequestUri?.ToString()??update.Asset.Url);
            if(response.StatusCode==HttpStatusCode.PartialContent)
            {
                var range=response.Content.Headers.ContentRange;
                if(range?.From!=offset || range.Length!=update.Asset.Size) { throw new AppUpdateException("The server returned an invalid download range."); }
            }
            else { offset=0; }
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer=new byte[81920];
            if(offset>0)
            {
                await using var prefix=File.OpenRead(partial); int count;
                while((count=await prefix.ReadAsync(buffer,ct).ConfigureAwait(false))>0) { hash.AppendData(buffer,0,count); }
            }
            await using(var output=new FileStream(partial,offset>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,81920,FileOptions.Asynchronous))
            await using(var input=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            {
                long total=offset; progress?.Report((double)total/update.Asset.Size); int count;
                while((count=await input.ReadAsync(buffer,idle.Token).ConfigureAwait(false))>0)
                {
                    idle.CancelAfter(TimeSpan.FromSeconds(45));
                    total+=count;
                    if(total>update.Asset.Size) { throw new AppUpdateException("The installer exceeds its signed size.") { IntegrityFailure=true }; }
                    hash.AppendData(buffer,0,count); await output.WriteAsync(buffer.AsMemory(0,count),ct).ConfigureAwait(false); progress?.Report((double)total/update.Asset.Size);
                }
                if(total!=update.Asset.Size) { throw new AppUpdateException("Download interrupted. Your partial file is kept for resuming."); }
                if(!Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(update.Asset.Sha256,StringComparison.OrdinalIgnoreCase)) { throw new AppUpdateException("Installer checksum mismatch; download rejected.") { IntegrityFailure=true }; }
            }
            File.Move(partial,target,true); return target;
        }
        catch(AppUpdateException ex) when(ex.IntegrityFailure)
        {
            var name=Path.GetFileName(new Uri(update.Asset.Url).AbsolutePath); TryDelete(Path.Combine(directory,name)+".part"); throw;
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested) { throw new AppUpdateException("Download timed out; your partial file is kept for resuming."); }
        catch(HttpRequestException ex) { throw new AppUpdateException("Download interrupted; resume is available. "+ex.Message); }
        finally { _downloadGate.Release(); }
    }
}
