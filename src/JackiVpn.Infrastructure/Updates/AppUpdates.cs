using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using JackiVpn.Domain;
using JackiVpn.Domain.Common;
using Microsoft.Extensions.Logging;

namespace JackiVpn.Infrastructure.Updates;

public sealed record AppUpdateAsset(
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("size")] long Size);

/// <summary>
/// The signed app update feed (<c>latest.json</c>). One file serves every platform:
/// <c>windows</c> is the MSI, <c>android</c> maps an ABI (arm64-v8a, armeabi-v7a, x86_64) to its APK.
/// </summary>
public sealed record AppUpdateFeed(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("published")] DateTimeOffset Published,
    [property: JsonPropertyName("mandatory")] bool Mandatory,
    [property: JsonPropertyName("notes")] IReadOnlyDictionary<string, string>? Notes,
    [property: JsonPropertyName("windows")] AppUpdateAsset? Windows,
    [property: JsonPropertyName("android")] IReadOnlyDictionary<string, AppUpdateAsset>? Android,
    [property: JsonPropertyName("linux")] IReadOnlyDictionary<string, AppUpdateAsset>? Linux = null,
    [property: JsonPropertyName("ibar")] AppUpdateAsset? Ibar = null);

/// <summary>An update for this device: newer than the running version, with the asset for this platform.</summary>
public sealed record AppUpdate(Version Version, string VersionText, bool Mandatory, string? NotesEn, string? NotesFa, AppUpdateAsset Asset, DateTimeOffset Published)
{
    public bool BrowserOnly { get; init; }
    public string SourceName => BrowserOnly ? "GitHub" : "IBOX relay";
    public string? ReleasePageUrl { get; init; }
    public string Notes(bool persian) => (persian ? NotesFa ?? NotesEn : NotesEn ?? NotesFa) ?? string.Empty;
}

public sealed class AppUpdateException(string message) : Exception(message) { public bool IntegrityFailure { get; init; } }

/// <summary>
/// Checks the update feed and downloads installers. Trust comes only from the pinned release key: the feed must
/// carry a valid ECDSA P-256 signature, an installer must match the signed SHA-256 and size, and installers are
/// only fetched over HTTPS from the official domains. Older or equal versions are never offered (no downgrade
/// through a replayed old feed).
/// </summary>
public sealed partial class AppUpdateService : IDisposable
{
    private const int MaxFeedBytes = 64 * 1024;
    private const long MaxInstallerBytes = 450L * 1024 * 1024;
    private readonly HttpClient _http;
    private readonly string _feedUrl;
    private readonly string _publicKeyPem;
    private readonly ILogger _logger;

    public AppUpdateService(ILogger logger, string? feedUrl = null, string? publicKeyPem = null, HttpMessageHandler? handler = null)
    {
        _logger = logger;
        _feedUrl = feedUrl ?? ProductInfo.UpdateFeedUrl;
        _publicKeyPem = publicKeyPem ?? ProductInfo.UpdatePublicKeyPem;
        _http = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 3,
        })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(ProductInfo.UserAgentProduct + "-Updater/1");
    }

    /// <summary>Hosts allowed for installers: HTTPS on the official domains (tests may add their own).</summary>
    public IReadOnlyList<string> AllowedHosts { get; init; } = ProductInfo.OfficialProviderDomains;

    /// <summary>Allows plain HTTP (tests on loopback only).</summary>
    public bool AllowInsecureForTests { get; init; }

    /// <summary>Returns the update for this platform, or null when this version is current.</summary>
    /// <param name="platform">"windows" or "android".</param>
    /// <param name="abi">Android ABI (arm64-v8a, armeabi-v7a, x86_64); ignored on Windows.</param>
    private async Task<AppUpdate?> CheckRelayAsync(Version current, string platform, string? abi, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        byte[] feed;
        byte[] signature;
        try
        {
            feed = await GetSmallAsync(_feedUrl, timeout.Token).ConfigureAwait(false);
            var sigText = System.Text.Encoding.ASCII.GetString(await GetSmallAsync(_feedUrl + ".sig", timeout.Token).ConfigureAwait(false)).Trim();
            try { signature = Convert.FromBase64String(sigText); }
            catch (FormatException) { throw new AppUpdateException("The update signature is malformed.") { IntegrityFailure = true }; }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException)
        {
            ct.ThrowIfCancellationRequested();
            var refused = ex is HttpRequestException { StatusCode: { } status } && status != HttpStatusCode.NotFound && (int)status < 500;
            throw new AppUpdateException("Could not reach the update server: " + ex.Message) { IntegrityFailure = refused };
        }

        AppUpdateFeed parsed;
        try { parsed = Verify(feed, signature, _publicKeyPem) ?? throw new AppUpdateException("The update information is not signed by IBOX; ignored.") { IntegrityFailure = true }; }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException) { throw new AppUpdateException("The update signature is invalid.") { IntegrityFailure = true }; }
        if (!Version.TryParse(parsed.Version, out var latest) || latest <= Normalize(current))
        {
            return null;
        }

        var asset = platform switch
        {
            "windows" => parsed.Windows,
            "ibar" => parsed.Ibar,
            "linux" => parsed.Linux?.GetValueOrDefault("deb"),
            "linux-tar" => parsed.Linux?.GetValueOrDefault("tar.gz"),
            "android" => abi is not null ? parsed.Android?.GetValueOrDefault(abi) : null,
            _ => null,
        };
        if (asset is null)
        {
            _logger.LogInformation("Update {Version} has no installer for {Platform}/{Abi}.", parsed.Version, platform, abi);
            return null;
        }

        ValidateUrl(asset.Url);
        if (asset.Sha256.Length != 64 || asset.Size is <= 0 or > MaxInstallerBytes)
        {
            throw new AppUpdateException("The update information is invalid.") { IntegrityFailure = true };
        }

        string? Note(string lang) => parsed.Notes is { } n && n.TryGetValue(lang, out var v) ? v : null;
        _logger.LogInformation("Update available: {Current} -> {Latest}.", current, latest);
        return new AppUpdate(latest, parsed.Version, parsed.Mandatory, Note("en"), Note("fa"), asset, parsed.Published);
    }

    /// <summary>
    /// Downloads the installer into <paramref name="directory"/> and verifies size and SHA-256 while streaming.
    /// Returns the verified file; anything that does not match is deleted.
    /// </summary>
    public Task<string> DownloadAsync(AppUpdate update, string directory, IProgress<double>? progress, CancellationToken ct) => DownloadResumableAsync(update, directory, progress, ct);

    /// <summary>Feed bytes are accepted only with a valid signature from the pinned key.</summary>
    public static AppUpdateFeed? Verify(byte[] feed, byte[] signature, string publicKeyPem)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(signature);
        using var key = ECDsa.Create();
        key.ImportFromPem(publicKeyPem);
        var format = signature.Length == 64 ? DSASignatureFormat.IeeeP1363FixedFieldConcatenation : DSASignatureFormat.Rfc3279DerSequence;
        if (!key.VerifyData(feed, signature, HashAlgorithmName.SHA256, format))
        {
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<AppUpdateFeed>(feed);
            return parsed is { SchemaVersion: 1 } ? parsed : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Signs feed bytes (release machine only).</summary>
    public static string Sign(byte[] feed, string privateKeyPem)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(privateKeyPem);
        return Convert.ToBase64String(key.SignData(feed, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    /// <summary>1.2 == 1.2.0 == 1.2.0.0 for comparisons.</summary>
    public static Version Normalize(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));

    private void ValidateUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !(uri.Scheme == Uri.UriSchemeHttps || (AllowInsecureForTests && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            || !(NetText.IsHostInDomains(uri.IdnHost, AllowedHosts) || (AllowInsecureForTests && uri.IsLoopback)))
        {
            throw new AppUpdateException("The update download address is not an official IBOX address; rejected.") { IntegrityFailure = true };
        }
    }

    private async Task<byte[]> GetSmallAsync(string url, CancellationToken ct)
    {
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxFeedBytes)
            {
                throw new IOException("Update information is too large.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Dispose() => _http.Dispose();
}
