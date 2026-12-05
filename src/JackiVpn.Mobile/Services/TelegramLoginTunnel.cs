using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using JackiVpn.Application.Account;
using JackiVpn.Cores;
using JackiVpn.Cores.Hosting;
using JackiVpn.Domain.Connection;
using JackiVpn.Domain.Cores;
using JackiVpn.Domain.Settings;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Platforms.Android;

namespace JackiVpn.Mobile.Services;

internal sealed class TelegramLoginTunnel : IAsyncDisposable
{
    private static readonly SemaphoreSlim Gate = new(1,1);
    private static TelegramLoginTunnel? _current;
    private readonly CoreProcess _process;
    private readonly int _port;
    private readonly string _user;
    private readonly Uri _endpoint;
    private readonly string _authorization;
    private readonly CancellationTokenSource _expiry = new();
    private int _disposed;
    private TelegramLoginTunnel(CoreProcess process,int port,string user,Uri endpoint,string authorization)
        =>(_process,_port,_user,_endpoint,_authorization)=(process,port,user,endpoint,authorization);

    private static string Tx(string en,string fa)=>L.IsPersian?fa:en;
    private static HttpClient Client()=>new(new HttpClientHandler {AllowAutoRedirect=false}) {Timeout=TimeSpan.FromSeconds(5)};
    public static async Task<TelegramLoginTunnel?> BeginAsync(MobileServices services,Action<string> status,CancellationToken ct)
    {
        var configured=typeof(TelegramLoginTunnel).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="IboxLoginTunnelEndpoint")?.Value;
        if(string.IsNullOrWhiteSpace(configured)) return null;
        if(!Uri.TryCreate(configured,UriKind.Absolute,out var endpoint) || endpoint.Scheme!="https" || endpoint.UserInfo.Length>0 || endpoint.AbsolutePath!="/lease" || endpoint.Query.Length>0 || endpoint.Fragment.Length>0) throw new InvalidOperationException("Invalid sign-in tunnel endpoint.");
        await Gate.WaitAsync(ct);
        try
        {
            if(_current is not null) throw new InvalidOperationException(Tx("A sign-in tunnel is already running.","اتصال موقت ورود از قبل فعال است."));
            if(!ConnectionStateRules.IsIdle(services.Orchestrator.State)) return null;
            if(JackiVpnService.Current?.ClaudeHolding==true) throw new InvalidOperationException(Tx("Connect your regular IBOX VPN first; Claude protection is holding this tunnel.","حفاظت Claude فعال است؛ ابتدا به VPN معمولی IBOX وصل شو تا حفاظت آن قطع نشود."));
            if(JackiVpnService.Current?.IsTunnelOpen==true) return null;
            status(Tx("Preparing a secure 60-second Telegram connection…","در حال آماده‌سازی اتصال امن ۶۰ ثانیه‌ای تلگرام…"));
            if(Platform.CurrentActivity is not {} activity || !await VpnPermission.RequestAsync(activity)) throw new InvalidOperationException(Tx("VPN permission is needed for temporary sign-in.","اتصال موقت ورود به اجازهٔ VPN نیاز دارد."));
            if(OperatingSystem.IsAndroidVersionAtLeast(33)) await Permissions.RequestAsync<Permissions.PostNotifications>();
            using var http=Client();
            using var response=await http.PostAsync(endpoint,null,ct);
            if(!response.IsSuccessStatusCode) throw new InvalidOperationException(Tx("The temporary sign-in connection is unavailable. Try again later.","اتصال موقت ورود در دسترس نیست؛ کمی بعد دوباره امتحان کن."));
            if(response.Content.Headers.ContentLength is >8192) throw new InvalidOperationException("Invalid sign-in lease.");
            await response.Content.LoadIntoBufferAsync(8192,ct);
            var lease=JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))?.AsObject()??throw new InvalidOperationException("Invalid sign-in lease.");
            var host=lease["host"]?.GetValue<string>();var remotePort=lease["port"]?.GetValue<int>()??0;
            var user=lease["username"]?.GetValue<string>()??"";var password=lease["password"]?.GetValue<string>()??"";
            var expires=DateTimeOffset.FromUnixTimeSeconds(lease["expires_unix"]?.GetValue<long>()??0);
            var seconds=(expires-DateTimeOffset.UtcNow).TotalSeconds;
            if(host!=endpoint.Host || remotePort!=endpoint.Port || seconds<=0 || seconds>60 || lease["ttl_seconds"]?.GetValue<int>()!=60 || lease["byte_cap"]?.GetValue<int>() is not (>0 and <=2097152) || user.Length is <16 or >100 || password.Length is <24 or >100) throw new InvalidOperationException("Invalid sign-in lease.");
            var packages=InstalledLoginApps();
            if(packages.Count==0) throw new InvalidOperationException(Tx("Install Telegram or a browser to sign in.","برای ورود، تلگرام یا مرورگر نصب کن."));
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            var localUser=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));var localPassword=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var config=new JsonObject
            {
                ["log"]=new JsonObject {["disabled"]=true},
                ["dns"]=new JsonObject {["servers"]=new JsonArray(new JsonObject {["type"]="local",["tag"]="local"})},
                ["inbounds"]=new JsonArray(new JsonObject {["type"]="mixed",["listen"]="127.0.0.1",["listen_port"]=port,["users"]=new JsonArray(new JsonObject {["username"]=localUser,["password"]=localPassword})}),
                ["outbounds"]=new JsonArray(new JsonObject {["type"]="http",["tag"]="login",["server"]=host,["server_port"]=remotePort,["username"]=user,["password"]=password,["tls"]=new JsonObject {["enabled"]=true,["server_name"]=host,["min_version"]="1.3"}}),
                ["route"]=new JsonObject {["rules"]=new JsonArray(new JsonObject {["port"]=53,["action"]="hijack-dns"},new JsonObject {["network"]="udp",["action"]="reject"}),["default_domain_resolver"]="local",["final"]="login"}
            };
            var generated=new GeneratedCoreConfig {Kind=CoreKind.SingBox,Session=SessionKind.SystemProxy,Json=config.ToJsonString(),Report=new CapabilityReport(CoreKind.SingBox,[]),Secrets=[user,password,localUser,localPassword]};
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
            var validation=await Task.Run(()=>services.SingBox.ValidateAsync(generated,deadline.Token),deadline.Token);
            if(!validation.IsValid) throw new InvalidOperationException(Tx("The sign-in tunnel could not start safely.","اتصال موقت ورود به‌صورت امن راه‌اندازی نشد."));
            using var binary=await Task.Run(()=>services.Catalog.Verify(CoreKind.SingBox),deadline.Token);
            var process=await CoreProcess.StartAsync(binary,services.SingBox.BuildLaunchSpec(Path.Combine(services.DataDir,"login-run")),generated,services.Logger,deadline.Token);
            var authorization=Convert.ToBase64String(Encoding.ASCII.GetBytes(user+":"+password));
            var session=new TelegramLoginTunnel(process,port,localUser,endpoint,authorization);_current=session;
            try
            {
                for(var attempt=0;attempt<40;attempt++)
                {
                    if(process.HasExited) throw new InvalidOperationException("Sign-in tunnel stopped.");
                    try {using var probe=new TcpClient();await probe.ConnectAsync(IPAddress.Loopback,port,deadline.Token);break;}
                    catch(SocketException) when(attempt<39) {await Task.Delay(50,deadline.Token);}
                }
                var service=await JackiVpnService.EnsureStartedAsync(global::Android.App.Application.Context,TimeSpan.FromSeconds(5),deadline.Token);
                service.OpenTunnel(new TunnelOptions(port,localUser,localPassword,1400,true,SplitTunnelMode.OnlySelected,TunnelOptions.JoinPackages(packages)) {StrictSelected=true,Metered=true});
                service.UpdateNotification(Tx("Telegram sign-in · up to 60 seconds","ورود تلگرام · حداکثر ۶۰ ثانیه"),Tx("Temporary connection · 2 MB limit","اتصال موقت · سقف ۲ مگابایت"));
                _=session.ExpireAsync(TimeSpan.FromSeconds(Math.Max(0,(expires-DateTimeOffset.UtcNow).TotalSeconds)));
                status(Tx("Secure sign-in connection is on for up to one minute.","اتصال امن ورود برای حداکثر یک دقیقه روشن است."));
                return session;
            }
            catch {await session.DisposeAsync();throw;}
        }
        finally {Gate.Release();}
    }
    private static List<string> InstalledLoginApps()
    {
        var manager=global::Android.App.Application.Context.PackageManager!;
        var names=new HashSet<string>(StringComparer.Ordinal) {"org.telegram.messenger","org.telegram.messenger.web","org.thunderdog.challegram","com.android.chrome","org.mozilla.firefox","com.sec.android.app.sbrowser","com.microsoft.emmx","com.brave.browser"};
        var intent=new global::Android.Content.Intent(global::Android.Content.Intent.ActionView,global::Android.Net.Uri.Parse("https://oauth.telegram.org"));
        var resolved=manager.ResolveActivity(intent,global::Android.Content.PM.PackageInfoFlags.MatchDefaultOnly)?.ActivityInfo?.PackageName;
        if(resolved is not null && resolved!="android") names.Add(resolved);
        return names.Where(name=>{try {manager.GetPackageInfo(name,global::Android.Content.PM.PackageInfoFlags.MetaData);return true;}catch(global::Android.Content.PM.PackageManager.NameNotFoundException){return false;}}).ToList();
    }
    private async Task ExpireAsync(TimeSpan remaining)
    {
        try {await Task.Delay(remaining,_expiry.Token);await DisposeAsync();}
        catch(OperationCanceledException) { }
    }
    public static async Task StopCurrentAsync() {if(_current is {} active) await active.DisposeAsync();}
    public async ValueTask DisposeAsync()
    {
        if(Interlocked.Exchange(ref _disposed,1)!=0) return;
        _expiry.Cancel();
        JackiVpnService.Current?.CloseLoginTunnel(_port,_user);
        await _process.DisposeAsync();
        if(ReferenceEquals(_current,this)) _current=null;
        try
        {
            using var http=Client();using var request=new HttpRequestMessage(HttpMethod.Delete,_endpoint);
            request.Headers.Authorization=new AuthenticationHeaderValue("Basic",_authorization);
            using var response=await http.SendAsync(request);
        }
        catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException) { }
        _expiry.Dispose();
    }
}
