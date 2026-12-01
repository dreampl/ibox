using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using JackiVpn.Infrastructure.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
namespace JackiVpn.Linux.UiTests;
public sealed class LinuxUpdateTests
{
    [Theory]
    [InlineData("/opt/jackivpn/",true,"linux")]
    [InlineData("/home/user/IBOX/opt/jackivpn",true,"linux-tar")]
    [InlineData("/home/user/IBOX/",false,"linux-tar")]
    public void Installer_matches_the_running_copy(string path,bool installed,string expected)=>Assert.Equal(expected,LinuxUpdateSession.Platform(path,installed));
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> send):HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken ct)=>Task.FromResult(send(message)); }
    [Fact]
    public async Task Current_version_reports_a_visible_result()
    {
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var feed=JsonSerializer.SerializeToUtf8Bytes(new AppUpdateFeed(1,"2.3.7",DateTimeOffset.UtcNow,false,null,null,null));
        using var service=new AppUpdateService(NullLogger.Instance,publicKeyPem:key.ExportSubjectPublicKeyInfoPem(),handler:new Handler(r=>new(HttpStatusCode.OK) { Content=r.RequestUri!.AbsolutePath.EndsWith(".sig",StringComparison.Ordinal)?new StringContent(AppUpdateService.Sign(feed,key.ExportPkcs8PrivateKeyPem())):new ByteArrayContent(feed) }));
        var monitor=new UpdateMonitor(service,()=>new(),new(2,3,7),"linux",null,NullLogger.Instance);var session=new LinuxUpdateSession(monitor,Path.GetTempPath(),()=>Task.CompletedTask,(_,_)=>Task.FromResult(0));
        await session.CheckAsync(TestContext.Current.CancellationToken);Assert.Contains("No newer version",session.DisplayStatus);Assert.False(session.IsChecking);
    }
    [Fact]
    public async Task Unreachable_sources_show_the_error_instead_of_empty_notes()
    {
        using var service=new AppUpdateService(NullLogger.Instance,handler:new Handler(_=>new(HttpStatusCode.ServiceUnavailable)));
        var monitor=new UpdateMonitor(service,()=>new(),new(2,3,7),"linux",null,NullLogger.Instance);var session=new LinuxUpdateSession(monitor,Path.GetTempPath(),()=>Task.CompletedTask,(_,_)=>Task.FromResult(0));
        await session.CheckAsync(TestContext.Current.CancellationToken);Assert.Contains("unavailable",session.DisplayStatus);Assert.False(session.IsChecking);
    }
    [Fact]
    public async Task A_session_retains_verified_download_and_progress_for_the_next_view()
    {
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var bytes=RandomNumberGenerator.GetBytes(64);
        var asset=new AppUpdateAsset("https://sub.jackidrive.ir:2083/sub/_dl/ibox/9.0.0/ibox_9.0.0_amd64.deb",Convert.ToHexStringLower(SHA256.HashData(bytes)),bytes.Length);
        var feed=JsonSerializer.SerializeToUtf8Bytes(new AppUpdateFeed(1,"9.0.0",DateTimeOffset.UtcNow,false,null,null,null,new Dictionary<string,AppUpdateAsset>{{"deb",asset}}));
        using var service=new AppUpdateService(NullLogger.Instance,publicKeyPem:key.ExportSubjectPublicKeyInfoPem(),handler:new Handler(r=>new(HttpStatusCode.OK) { Content=r.RequestUri!.AbsolutePath.EndsWith(".sig",StringComparison.Ordinal)?new StringContent(AppUpdateService.Sign(feed,key.ExportPkcs8PrivateKeyPem())):new ByteArrayContent(r.RequestUri.AbsolutePath.EndsWith("latest.json",StringComparison.Ordinal)?feed:bytes) }));
        var root=Path.Combine(Path.GetTempPath(),"ibox-session-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var monitor=new UpdateMonitor(service,()=>new(),new(2,3,7),"linux",null,NullLogger.Instance);var installs=0;
            var session=new LinuxUpdateSession(monitor,root,()=>Task.CompletedTask,(_,_)=>{installs++;return Task.FromResult(0);});await session.CheckAsync(TestContext.Current.CancellationToken);await session.InstallAsync(TestContext.Current.CancellationToken);
            Assert.Equal(1,installs);Assert.NotNull(session.DownloadedFile);Assert.True(File.Exists(session.DownloadedFile));Assert.Contains("installed",session.DisplayStatus);Assert.False(session.IsBusy);
        }
        finally { Directory.Delete(root,true); }
    }
}
