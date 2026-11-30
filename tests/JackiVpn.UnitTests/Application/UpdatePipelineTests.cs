using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using JackiVpn.Infrastructure.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Data.Sqlite;
using System.IO.Compression;
namespace JackiVpn.UnitTests.Application;
public sealed class UpdatePipelineTests
{
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond):HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(respond(request)); }
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static AppUpdate Update(byte[] bytes)=>new(new Version(9,0,0),"9.0.0",false,"Changes","تغییرات",new("https://sub.jackidrive.ir:2083/sub/_dl/ibox/9.0.0/app.apk",Convert.ToHexStringLower(SHA256.HashData(bytes)),bytes.Length),DateTimeOffset.UtcNow);
    [Fact]
    public async Task Relay_404_uses_official_GitHub_browser_download_and_preserves_languages()
    {
        using var service=new AppUpdateService(NullLogger.Instance,handler:new Handler(r=>r.RequestUri!.Host=="api.github.com"?new(HttpStatusCode.OK) { Content=new StringContent(JsonSerializer.Serialize(new { tag_name="v9.0.0",html_url="https://github.com/dreampl/ibox/releases/tag/v9.0.0",body="## English\nNew feature\n## فارسی\nویژگی تازه",assets=new[] { new { name="IBOX-9.0.0-android-arm64-v8a.apk",browser_download_url="https://github.com/dreampl/ibox/releases/download/v9.0.0/IBOX-9.0.0-android-arm64-v8a.apk" } } })) }:new(HttpStatusCode.NotFound)));
        var update=await service.CheckAsync(new(2,3,6),"android","arm64-v8a",Ct);
        update.Should().NotBeNull(); update!.BrowserOnly.Should().BeTrue(); update.NotesFa.Should().Be("ویژگی تازه"); update.Asset.Url.Should().EndWith("arm64-v8a.apk");
        await service.Invoking(s=>s.DownloadAsync(update,Path.GetTempPath(),null,Ct)).Should().ThrowAsync<AppUpdateException>();
    }
    [Fact]
    public async Task Invalid_signature_never_checks_GitHub()
    {
        var github=false; using var service=new AppUpdateService(NullLogger.Instance,handler:new Handler(r=>
        {
            github|=r.RequestUri!.Host=="api.github.com";
            return new(HttpStatusCode.OK) { Content=new StringContent(r.RequestUri.AbsolutePath.EndsWith(".sig",StringComparison.Ordinal)?"invalid-base64":"{}") };
        }));
        await service.Invoking(s=>s.CheckAsync(new(2,3,6),"windows",null,Ct)).Should().ThrowAsync<AppUpdateException>().Where(e=>e.IntegrityFailure); github.Should().BeFalse();
    }
    [Fact]
    public async Task Existing_partial_is_hashed_and_resumed_from_its_exact_offset()
    {
        var bytes=RandomNumberGenerator.GetBytes(8192); var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()); Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(dir,"app.apk.part"),bytes[..1024],Ct);
            using var service=new AppUpdateService(NullLogger.Instance,handler:new Handler(r=>
            {
                r.Headers.Range!.Ranges.Single().From.Should().Be(1024);
                var response=new HttpResponseMessage(HttpStatusCode.PartialContent) { Content=new ByteArrayContent(bytes[1024..]) };
                response.Content.Headers.ContentRange=new ContentRangeHeaderValue(1024,8191,8192); return response;
            }));
            var file=await service.DownloadAsync(Update(bytes),dir,null,Ct); (await File.ReadAllBytesAsync(file,Ct)).Should().Equal(bytes); File.Exists(file+".part").Should().BeFalse();
        }
        finally { Directory.Delete(dir,true); }
    }
    [Fact]
    public async Task Server_without_range_support_restarts_the_partial_safely()
    {
        var bytes=RandomNumberGenerator.GetBytes(500); var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()); Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(dir,"app.apk.part"),new byte[40],Ct);
            using var service=new AppUpdateService(NullLogger.Instance,handler:new Handler(_=>new(HttpStatusCode.OK) { Content=new ByteArrayContent(bytes) }));
            var file=await service.DownloadAsync(Update(bytes),dir,null,Ct); (await File.ReadAllBytesAsync(file,Ct)).Should().Equal(bytes);
        }
        finally { Directory.Delete(dir,true); }
    }
    [Fact]
    public async Task Backup_contains_a_consistent_SQLite_snapshot_and_excludes_update_payloads()
    {
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()); Directory.CreateDirectory(dir); var folder=Path.Combine(dir,"updates");Directory.CreateDirectory(folder);
        try
        {
            await using var db=new SqliteConnection("Data Source="+Path.Combine(dir,"jackivpn.db")); await db.OpenAsync(Ct);
            using var command=db.CreateCommand();command.CommandText="PRAGMA journal_mode=WAL; CREATE TABLE items(id INTEGER); INSERT INTO items VALUES(42);";await command.ExecuteNonQueryAsync(Ct);
            await File.WriteAllTextAsync(Path.Combine(dir,"settings.json"),"unchanged",Ct);await File.WriteAllBytesAsync(Path.Combine(folder,"app.apk"),new byte[40],Ct);
            var archive=await UpdateDataBackup.CreateAsync(dir,folder,Ct); using var zip=ZipFile.OpenRead(archive); zip.Entries.Should().NotContain(e=>e.FullName.StartsWith("updates/",StringComparison.Ordinal)||e.FullName.EndsWith("-wal",StringComparison.Ordinal));
            var restored=Path.Combine(folder,"check.db");zip.GetEntry("jackivpn.db")!.ExtractToFile(restored);
            await using var copy=new SqliteConnection("Data Source="+restored);await copy.OpenAsync(Ct);using var read=copy.CreateCommand();read.CommandText="SELECT id FROM items";(await read.ExecuteScalarAsync(Ct)).Should().Be(42L);
            (await File.ReadAllTextAsync(Path.Combine(dir,"settings.json"),Ct)).Should().Be("unchanged");
        }
        finally { SqliteConnection.ClearAllPools(); Directory.Delete(dir,true); }
    }
}
