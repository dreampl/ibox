#pragma warning disable CA2255
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Pages;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Review;
internal static class MobileLiveReview
{
    private static object? Field(object obj,string field)=>obj.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(obj);
    private static void Set(object obj,string field,object? value)=>obj.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(obj,value);
    [ModuleInitializer]
    internal static void Start()
    {
        if(global::Android.App.Application.Context.PackageName!="com.jacki.vpn.review") {return;}
        _ = Task.Run(async()=>
        {
            var dir=global::Android.App.Application.Context.FilesDir!.AbsolutePath;
            var command=Path.Combine(dir,"review-action.txt");var output=Path.Combine(dir,"review-result.json");
            var until=DateTime.UtcNow.AddHours(2);
            while(DateTime.UtcNow<until)
            {
                await Task.Delay(250);
                if(!File.Exists(command)) {continue;}
                var action=File.ReadAllText(command).Trim();File.Delete(command);
                try
                {
                    var readyUntil=DateTime.UtcNow.AddSeconds(30);
                    while(Shell.Current is null && DateTime.UtcNow<readyUntil)await Task.Delay(100);
                    var result=await MainThread.InvokeOnMainThreadAsync(()=>Run(action));
                    File.WriteAllText(output,JsonSerializer.Serialize(result));
                }
                catch(Exception ex) {File.WriteAllText(output,JsonSerializer.Serialize(new {error=ex.ToString()}));}
            }
        });
    }
    private static async Task<object> Run(string action)
    {
        Platform.CurrentActivity?.Window?.AddFlags(global::Android.Views.WindowManagerFlags.KeepScreenOn);
        if(action=="motion:enhanced")
        {
            var services=MobileServices.Instance!;await services.InitializeSettingsAsync();
            services.Settings.Update(s=>s with {Ui=s.Ui with {MobileVisualProfile="enhanced",ReduceMotion=false}});
            Motion.Configure(services.Settings.Current.Ui);
            return new {reduced=Motion.Reduced,enhanced=Motion.Enhanced,free=Motion.AnimationFreeBuild};
        }
        if(action is "native-header" or "native-header-refresh")
        {
            if(action.EndsWith("refresh",StringComparison.Ordinal))((MainActivity)Platform.CurrentActivity!).ApplyBars();
            var records=new List<object>();
            void Walk(global::Android.Views.View view)
            {
                var at=new int[2];view.GetLocationOnScreen(at);
                if(view.Visibility==global::Android.Views.ViewStates.Visible && at[1]<100 && view.Height>0)
                    records.Add(new {type=view.GetType().FullName,y=at[1],height=view.Height,color=(view.Background as global::Android.Graphics.Drawables.ColorDrawable)?.Color.ToArgb(),status=((view as Google.Android.Material.AppBar.AppBarLayout)?.StatusBarForeground as global::Android.Graphics.Drawables.ColorDrawable)?.Color.ToArgb()});
                if(view is global::Android.Views.ViewGroup group)for(var i=0;i<group.ChildCount;i++)Walk(group.GetChildAt(i)!);
            }
            Walk(Platform.CurrentActivity!.Window!.DecorView);
            var page=Shell.Current.Navigation.NavigationStack.OfType<AccountManagementPage>().LastOrDefault();
            var segment=page is null?null:(SegmentedControl)Field(page,"_categories")!;
            var rail=segment?.Content as Border;
            return new {mode=Platform.CurrentActivity.Resources!.Configuration!.UiMode.ToString(),surface=Rtl.Res("Surface2").ToArgbHex(),railColor=rail?.BackgroundColor?.ToArgbHex(),railBrush=(rail?.Background as SolidColorBrush)?.Color?.ToArgbHex(),stroke=(rail?.Stroke as SolidColorBrush)?.Color?.ToArgbHex(),records};
        }
        if(action=="network-probe")
        {
            try
            {
                using var client=new HttpClient {Timeout=TimeSpan.FromSeconds(15)};
                using var response=await client.GetAsync("https://www.cloudflare.com/cdn-cgi/trace");
                var text=await response.Content.ReadAsStringAsync();
                return new {success=response.IsSuccessStatusCode,country=text.Split('\n').FirstOrDefault(l=>l.StartsWith("loc=",StringComparison.Ordinal))?[4..]};
            }
            catch(Exception ex) when(ex is HttpRequestException or TaskCanceledException) {return new {success=false,error=ex.GetType().Name};}
        }
        if(action=="servers-refresh")
        {
            var vm=(JackiVpn.Mobile.ViewModels.ServersViewModel)IPlatformApplication.Current!.Services.GetService(typeof(JackiVpn.Mobile.ViewModels.ServersViewModel))!;
            await vm.LoadAsync();return new {items=vm.Items.Count};
        }
        if(action.StartsWith("tour-page:"))
        {
            var tour=Shell.Current.Navigation.ModalStack.OfType<OnboardingPage>().Single();
            var method=action[10..];
            if(method is not ("Welcome" or "Account" or "Advanced" or "Sources" or "Graphics"))throw new ArgumentException("Unknown tour page");
            var target=tour.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance)!;
            target.Invoke(tour,target.GetParameters().Select(_=>(object?)Type.Missing).ToArray());
            await Task.Delay(600);return new {page=method};
        }
        if(action=="vpn-permission")
        {
            var intent=global::Android.Net.VpnService.Prepare(global::Android.App.Application.Context);
            if(intent is not null)Platform.CurrentActivity!.StartActivityForResult(intent,2199);
            return new {requested=intent is not null};
        }
        if(action=="back")
        {
            if(Shell.Current.Navigation.ModalStack.Count>0)await Shell.Current.Navigation.PopModalAsync(false);
            else if(Shell.Current.Navigation.NavigationStack.Count>1)await Shell.Current.Navigation.PopAsync(false);
            return new {modal=Shell.Current.Navigation.ModalStack.Count,pages=Shell.Current.Navigation.NavigationStack.Count};
        }
        if(action=="seed-profiles")
        {
            var services=MobileServices.Instance!;await services.InitializeAsync();
            foreach(var country in new[]{"NL","DE","US"})
                await services.ProfileService.ImportTextAsync("vless://"+Guid.NewGuid()+"@"+country.ToLowerInvariant()+".fixture.invalid:443?security=tls&type=tcp#"+country+"%20QA%20fixture",services.Lifetime);
            var servers=(JackiVpn.Mobile.ViewModels.ServersViewModel)IPlatformApplication.Current!.Services.GetService(typeof(JackiVpn.Mobile.ViewModels.ServersViewModel))!;
            await servers.LoadAsync();
            return new {count=(await services.Profiles.GetAllAsync(services.Lifetime)).Count};
        }
        if(action=="tour-state")
        {
            var tour=Shell.Current.Navigation.ModalStack.OfType<OnboardingPage>().LastOrDefault();
            return new {phase=tour is null?-1:Field(tour,"_phase"),main=MainNav.Current is not null,reduced=Motion.Reduced,enhanced=Motion.Enhanced};
        }
        if(action.StartsWith("cfg:"))
        {
            var parts=action.Split(':');var theme=Enum.Parse<JackiVpn.Domain.Settings.AppTheme>(parts[1]);
            var services=MobileServices.Instance!;
            services.Settings.Update(s=>s with {Ui=s.Ui with {Theme=theme,Language=parts[2]}});
            JackiVpn.Mobile.Services.Appearance.Apply(theme);JackiVpn.Mobile.Localization.L.Instance.Apply(parts[2]);
            await Task.Delay(300);
            return new {theme=services.Settings.Current.Ui.Theme.ToString(),language=services.Settings.Current.Ui.Language,flow=JackiVpn.Mobile.Localization.L.Flow.ToString()};
        }

        if(action=="startup-state")
            return new {main=MainNav.Current is not null,modal=Shell.Current.Navigation.ModalStack.Select(p=>p.GetType().Name).ToArray()};
        if(action=="tour-reset")
        {
            MobileServices.Instance!.Settings.Update(s=>s with {Ui=s.Ui with {OnboardingDone=false}});
            await MobileServices.Instance.Settings.FlushAsync();return new {reset=true};
        }
        if(action=="tour-complete")
        {
            var page=Shell.Current.Navigation.ModalStack.OfType<OnboardingPage>().Single();
            await (Task)page.GetType().GetMethod("Finish",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(page,new object[]{false})!;
            return new {main=MainNav.Current is not null,modal=Shell.Current.Navigation.ModalStack.Count};
        }
        if(action=="service-cycle")
        {
            var context=global::Android.App.Application.Context;
            if(global::Android.Net.VpnService.Prepare(context) is not null) return new {permission=false};
            var records=new List<object>();
            using var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);listener.Start();
            var port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            for(var i=0;i<5;i++)
            {
                var first=await JackiVpn.Mobile.Platforms.Android.JackiVpnService.EnsureStartedAsync(context,TimeSpan.FromSeconds(10),CancellationToken.None);
                var user=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
                var pass=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
                var options=new JackiVpn.Mobile.Platforms.Android.TunnelOptions(port,user,pass,1400,true,JackiVpn.Domain.Settings.SplitTunnelMode.OnlySelected,"com.android.settings") {StrictSelected=true};
                first.OpenTunnel(options);
                var initially=first.IsTunnelOpen && JackiVpn.Mobile.Platforms.Android.HevTunnel.IsRunning();
                await JackiVpn.Mobile.Platforms.Android.JackiVpnService.StopAsync(context,CancellationToken.None);
                var next=await JackiVpn.Mobile.Platforms.Android.JackiVpnService.EnsureStartedAsync(context,TimeSpan.FromSeconds(10),CancellationToken.None);
                next.OpenTunnel(options);first.CloseTunnel();await Task.Delay(150);
                var survived=next.IsTunnelOpen && JackiVpn.Mobile.Platforms.Android.HevTunnel.IsRunning();
                records.Add(new {cycle=i+1,initially,fresh=!ReferenceEquals(first,next),survived});
                await JackiVpn.Mobile.Platforms.Android.JackiVpnService.StopAsync(context,CancellationToken.None);
            }
            return records;
        }
        Element? root=MainNav.Current;while(root is not null && root is not MainPage) {root=root.Parent;}var main=(MainPage)root!;var host=MusicOverlay.Current!;
        if(action.StartsWith("connection:"))
        {
            var vm=(JackiVpn.Mobile.ViewModels.HomeViewModel)IPlatformApplication.Current!.Services.GetService(typeof(JackiVpn.Mobile.ViewModels.HomeViewModel))!;
            var connectionState=Enum.Parse<JackiVpn.Domain.Connection.ConnectionState>(action[11..]);
            var status=new JackiVpn.Domain.Connection.ConnectionStatus {State=connectionState,SmartModeActive=true,ProfileName="QA fixture",ConnectedSinceUtc=connectionState==JackiVpn.Domain.Connection.ConnectionState.Connected?DateTimeOffset.UtcNow.AddSeconds(-5):null,ExitCountryCode="DE"};
            vm.GetType().GetMethod("Apply",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(vm,new object[]{status});
            return new {state=connectionState.ToString(),text=vm.BigText,visual=vm.PowerVisual.ToString()};
        }
        if(action.StartsWith("settings-category:"))
        {
            var settings=((View?[])Field(main,"_views")!)[3]!;
            var grid=(Grid)((ContentView)settings).Content;
            ((SegmentedControl)grid.Children[1]).SelectedIndex=int.Parse(action[18..]);
            return new {category=action[18..]};
        }
        if(action=="frame-state")
        {
            var home=((View?[])Field(main,"_views")!)[0]!;
            return new {reduced=Motion.Reduced,enhanced=Motion.Enhanced,free=Motion.AnimationFreeBuild,
                globe=((IDispatcherTimer)Field(Field(home,"Globe")!,"_timer")!).IsRunning,
                glyph=Field(Field(home,"Power")!,"_glyphProgress"),morphing=Field(Field(home,"Power")!,"_glyphAnimating"),
                power=((IDispatcherTimer)Field(Field(home,"Power")!,"_timer")!).IsRunning};
        }
        if(action=="account-family" || action=="account-devices")
        {
            var services=MobileServices.Instance!;
            var page=new AccountManagementPage(services);
            await Shell.Current.Navigation.PushAsync(page);
            if(action=="account-family")
            {
                var scroll=(ScrollView)((Grid)page.Content!).Children[0];var body=(VerticalStackLayout)scroll.Content;((SegmentedControl)body.Children[1]).SelectedIndex=1;
                var response=new JackiVpn.Application.Account.ApiResult(System.Net.HttpStatusCode.OK,System.Text.Json.Nodes.JsonNode.Parse("""{"families":[{"id":"fixture-family","name":"خانوادهٔ من","owner":"Preview owner","used":5368709120,"total":53687091200,"permissions":{"manage":true,"create_account":false},"members":[{"key":"fixture-member","username":"عضو آزمایشی","used":1073741824,"cap":10737418240,"owner":false}]}]}""")!.AsObject(),null);
                page.GetType().GetMethod("Families",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(page,new object[]{response});
            }
            return new {fixture=action};
        }
        if(action.StartsWith("power:"))
        {
            var home=((View?[])Field(main,"_views")!)[0]!;var power=(PowerButton)Field(home,"Power")!;
            var key=action[6..];power.SetState(key=="off"?PowerVisual.Idle:PowerVisual.Connected,key+"Gradient",Colors.Blue);
            return new {mode=key,color=((Color)Field(power,"_face")!).ToArgbHex()};
        }
        if(action=="import-open")
        {
            var vm=(JackiVpn.Mobile.ViewModels.ServersViewModel)IPlatformApplication.Current!.Services.GetService(typeof(JackiVpn.Mobile.ViewModels.ServersViewModel))!;
            _=vm.ImportCommand.ExecuteAsync(null);await Task.Delay(200);return new {modal=Shell.Current.Navigation.ModalStack.LastOrDefault()?.GetType().Name};
        }
        if(action=="audit")
        {
            var auditViews=(View?[])Field(main,"_views")!;
            var current=(int)Field(main,"_current")!;var view=auditViews[current]!;
            var records=new List<object>();
            void Walk(Microsoft.Maui.IVisualTreeElement element)
            {
                if(element is VisualElement v && !v.IsVisible)return;
                if(element is SegmentedControl segment)records.Add(new {type="tabs",width=segment.Width,height=segment.Height});
                if(element is Label label && label.Handler?.PlatformView is global::Android.Widget.TextView native && native.Layout is {} layout)
                    records.Add(new {type="label",text=label.Text,width=label.Width,height=label.Height,lines=layout.LineCount,clipped=Enumerable.Range(0,layout.LineCount).Any(i=>layout.GetEllipsisCount(i)>0)});
                foreach(var child in element.GetVisualChildren())Walk(child);
            }
            Walk((Microsoft.Maui.IVisualTreeElement)view);
            return records;
        }
        if(action.StartsWith("tab:"))
        {
            var index=int.Parse(action[4..],System.Globalization.CultureInfo.InvariantCulture);
            await (Task)main.GetType().GetMethod("ShowAsync",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(main,new object[]{index})!;
            MainNav.Current!.Select(index,raise:false,animate:false);
            var selected=((View?[])Field(main,"_views")!)[index]!;
            var native=selected.Handler?.PlatformView as global::Android.Views.View;
            return new {tab=index,alpha=native?.Alpha,translation=native?.TranslationX};
        }
        if(action.StartsWith("globe:"))
        {
            var home=((View?[])Field(main,"_views")!)[0]!;
            var globe=(GlobeBackdrop)Field(home,"Globe")!;
            globe.SetState(action[6..]=="busy"?PowerVisual.Busy:action[6..]=="none"?PowerVisual.Idle:PowerVisual.Connected,action[6..]);
            return new {country=action[6..],timer=((IDispatcherTimer)Field(globe,"_timer")!).IsRunning};
        }
        if(action=="music")
        {
            if(Field(host,"_session") is null)
            {
                var session=new MiniAppPage(MobileServices.Instance!,true);
                Set(session,"_musicStarted",true);Set(session,"_page",new Uri("https://music-fixture.invalid/"));Set(host,"_session",session);
                host.Children.Add(session.MountMusic(host.Hide,()=>_ = host.ReleaseAsync()));
                var web=(WebView)Field(session,"_web")!;
                web.Source=new HtmlWebViewSource {BaseUrl="https://music-fixture.invalid/",Html=Html()};
            }
            await host.OpenAsync();
        }
        else if(action=="hide") {host.Hide();}
        else if(action=="close") {await host.ReleaseAsync();}
        else if(action=="play" || action=="pause")
        {
            var session=(MiniAppPage)Field(host,"_session")!;var web=(WebView)Field(session,"_web")!;
            await web.EvaluateJavaScriptAsync("document.getElementById('track')."+(action=="play"?"play()":"pause()"));
        }
        else if(action=="usage") {await PageNavigation.OpenAsync("usage");}
        else if(action=="usage-twice") {await Task.WhenAll(PageNavigation.OpenAsync("usage"),PageNavigation.OpenAsync("usage"));}
        else if(action=="tabs")
        {
            var switchTimes=new List<double>();
            foreach(var index in new[]{1,2,3,0,3,1,0,2,0}) {var clock=System.Diagnostics.Stopwatch.StartNew();await (Task)main.GetType().GetMethod("SwitchAsync",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(main,new object[]{index})!;switchTimes.Add(clock.Elapsed.TotalMilliseconds);}
            var times=new List<double>();var watch=new System.Diagnostics.Stopwatch();
            foreach(var index in new[]{1,2,3,0,3,1,0,2,0}) {watch.Restart();MainNav.Current!.Select(index,true,false);watch.Stop();times.Add(watch.Elapsed.TotalMilliseconds);}
            return new {switchTimes,times,children=((Grid)Field(main,"_host")!).Children.Count,navigation=Shell.Current.Navigation.NavigationStack.Select(p=>p?.GetType().Name??"ShellRoot").ToArray()};
        }
        var retained=Field(host,"_session") as MiniAppPage;string? state=null;
        if(retained is not null)
        {
            var web=(WebView)Field(retained,"_web")!;
            state=await web.EvaluateJavaScriptAsync("JSON.stringify({tick:window.tick||0,playing:!document.getElementById('track').paused,position:document.getElementById('track').currentTime})");
        }
        var views=(View?[])Field(main,"_views")!;
        var retention=(JackiVpn.Domain.Visuals.MusicPageRetention)Field(host,"_retention")!;
        var playback=retained is null?null:await retained.ReadMusicPlaybackAsync();
        var timer=(IDispatcherTimer)Field(host,"_timer")!;
        return new {action,retained=retained is not null,open=host.IsOpen,state,playback,playing=retention.Playing,reading=Field(host,"_reading"),timer=timer.IsRunning,ready=views.Count(v=>v?.Handler is not null),children=((Grid)Field(main,"_host")!).Children.Count,navigation=Shell.Current.Navigation.NavigationStack.Select(p=>p?.GetType().Name??"ShellRoot").ToArray()};
    }
    private static string Html()
    {
        using var stream=new MemoryStream();using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
        {
            var rate=8000;var samples=rate*2;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples*2);for(var i=0;i<samples;i++) {writer.Write((short)(Math.Sin(i*2*Math.PI*220/rate)*1500));}
        }
        return "<html><meta name='viewport' content='width=device-width'><body style='background:#111;color:white'><h2>IBOX offline music QA fixture</h2><audio id='track' loop controls src='data:audio/wav;base64,"+Convert.ToBase64String(stream.ToArray())+"'></audio><p id='counter'></p><script>window.tick=0;setInterval(()=>{document.getElementById('counter').textContent=++window.tick},1000)</script></body></html>";
    }
}
