using System.Text.Json.Nodes;
using JackiVpn.Domain;
using Microsoft.Extensions.Logging;

namespace JackiVpn.Infrastructure.Updates;

public sealed partial class AppUpdateService
{
    public async Task<AppUpdate?> CheckAsync(Version current, string platform, string? abi, CancellationToken ct)
    {
        try { return await CheckRelayAsync(current, platform, abi, ct).ConfigureAwait(false); }
        catch (AppUpdateException ex) when (!ex.IntegrityFailure)
        {
            ct.ThrowIfCancellationRequested();
            _logger.LogInformation("Relay update feed unavailable; checking the official GitHub release.");
            return await CheckGitHubAsync(current, platform, abi, ct).ConfigureAwait(false);
        }
    }
    private async Task<AppUpdate?> CheckGitHubAsync(Version current, string platform, string? abi, CancellationToken ct)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var data=JsonNode.Parse(await GetSmallAsync(ProductInfo.GitHubReleasesApi,timeout.Token).ConfigureAwait(false)) as JsonObject ?? throw new AppUpdateException("GitHub release information is invalid.");
            if(data["draft"]?.ToString()=="true" || data["prerelease"]?.ToString()=="true") { return null; }
            var tag=data["tag_name"]?.ToString().TrimStart('v','V');
            if(!Version.TryParse(tag,out var latest) || Normalize(latest)<=Normalize(current)) { return null; }
            var page=data["html_url"]?.ToString();
            if(!GitHubReleaseUrl(page,false)) { throw new AppUpdateException("GitHub returned an unexpected release address."); }
            var assets=(data["assets"] as JsonArray??[]).OfType<JsonObject>().ToArray();
            bool Matches(string name)=>platform switch
            {
                "windows" => name.StartsWith("IBOX-",StringComparison.OrdinalIgnoreCase)&&name.EndsWith("win-x64.msi",StringComparison.OrdinalIgnoreCase),
                "ibar" => name.StartsWith("IBAR-",StringComparison.OrdinalIgnoreCase)&&name.EndsWith("win-x64.msi",StringComparison.OrdinalIgnoreCase),
                "android" => abi is not null && name.EndsWith("android-"+abi+".apk",StringComparison.OrdinalIgnoreCase),
                "linux" => name.StartsWith("ibox_",StringComparison.OrdinalIgnoreCase)&&name.EndsWith("_amd64.deb",StringComparison.OrdinalIgnoreCase),
                "linux-tar" => name.StartsWith("ibox-",StringComparison.OrdinalIgnoreCase)&&name.EndsWith("linux-x64.tar.gz",StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
            var asset=assets.FirstOrDefault(a=>Matches(a["name"]?.ToString()??""));
            var url=asset?["browser_download_url"]?.ToString();
            if(!GitHubReleaseUrl(url,true)) { url=page; }
            var notes=data["body"]?.ToString()??"";
            var (fa,en)=ReleaseNotes.SplitLanguages(notes);
            // Signed metadata carries both languages even when the GitHub release body has only one.
            var feedAsset=assets.FirstOrDefault(a=>a["name"]?.ToString()=="latest.json");
            var sigAsset=assets.FirstOrDefault(a=>a["name"]?.ToString()=="latest.json.sig");
            if(feedAsset?["browser_download_url"]?.ToString() is { } feedUrl && sigAsset?["browser_download_url"]?.ToString() is { } sigUrl && GitHubReleaseUrl(feedUrl,true) && GitHubReleaseUrl(sigUrl,true))
            {
                try
                {
                    var feed=await GetSmallAsync(feedUrl,timeout.Token).ConfigureAwait(false);
                    var signature=Convert.FromBase64String(System.Text.Encoding.ASCII.GetString(await GetSmallAsync(sigUrl,timeout.Token).ConfigureAwait(false)).Trim());
                    var signed=Verify(feed,signature,_publicKeyPem);
                    if(signed?.Version==tag) { fa=signed.Notes?.GetValueOrDefault("fa")??fa; en=signed.Notes?.GetValueOrDefault("en")??en; }
                }
                catch(Exception ex) when(ex is HttpRequestException or IOException or FormatException or System.Security.Cryptography.CryptographicException or OperationCanceledException) { ct.ThrowIfCancellationRequested(); }
            }
            _=DateTimeOffset.TryParse(data["published_at"]?.ToString(),out var published);
            return new AppUpdate(latest,tag!,false,en,fa,new AppUpdateAsset(url!,"",0),published) { BrowserOnly=true,ReleasePageUrl=page };
        }
        catch(Exception ex) when(ex is HttpRequestException or IOException or System.Text.Json.JsonException or OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested(); throw new AppUpdateException("The relay and GitHub update sources are unavailable. Try again later.");
        }
    }
    public static bool GitHubReleaseUrl(string? text,bool asset) => Uri.TryCreate(text,UriKind.Absolute,out var uri) && uri.Scheme=="https" && uri.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.StartsWith(asset?"/dreampl/ibox/releases/download/":"/dreampl/ibox/releases/tag/",StringComparison.OrdinalIgnoreCase);
}

public static class ReleaseNotes
{
    public static (string? Fa,string? En) SplitLanguages(string body)
    {
        var lines=body.Replace("\r\n","\n",StringComparison.Ordinal).Split('\n');
        var fa=new List<string>(); var en=new List<string>(); var target=en;
        foreach(var line in lines)
        {
            var heading=line.Trim().TrimStart('#',' ').Trim();
            if(heading.Equals("فارسی",StringComparison.OrdinalIgnoreCase)||heading.Equals("Persian",StringComparison.OrdinalIgnoreCase)) { target=fa; continue; }
            if(heading.Equals("English",StringComparison.OrdinalIgnoreCase)) { target=en; continue; }
            target.Add(line);
        }
        return (fa.Count>0?string.Join('\n',fa).Trim():null,en.Count>0?string.Join('\n',en).Trim():null);
    }
    public static IReadOnlyList<string> Items(string? notes) => (notes??"").Replace("\r\n","\n",StringComparison.Ordinal).Split('\n').Select(x=>x.Trim().TrimStart('-','*','#',' ').Trim()).Where(x=>x.Length>0 && !x.StartsWith("[",StringComparison.Ordinal)).Take(24).ToArray();
}
