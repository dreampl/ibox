using JackiVpn.Mobile.Controls;
using Microsoft.Maui.Platform;

namespace JackiVpn.Mobile.Services;

internal static class PageNavigation
{
    private static readonly Dictionary<string,Page> Pages=new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim Gate=new(1,1);
    private static Shell? _owner;
    private static readonly Dictionary<string,Type> Routes=new(StringComparer.Ordinal)
    {
        ["usage"]=typeof(JackiVpn.Mobile.Pages.UsagePage),["apps"]=typeof(JackiVpn.Mobile.Pages.AppsPage),
        ["rules"]=typeof(JackiVpn.Mobile.Pages.RulesPage),["automations"]=typeof(JackiVpn.Mobile.Pages.AutomationsPage),
        ["ecosystem"]=typeof(JackiVpn.Mobile.Pages.EcosystemPage),
    };
    public static void Reset() { foreach(var page in Pages.Values) {if(Shell.Current?.Navigation.NavigationStack.Contains(page)!=true) {page.Handler?.DisconnectHandler();}} Pages.Clear();_owner=Shell.Current; }
    private static Page Get(string route,IServiceProvider services)
    {
        if(!ReferenceEquals(_owner,Shell.Current)) { Reset(); }
        if(!Pages.TryGetValue(route,out var page))
        {
            page=(Page)services.GetService(Routes[route])!;
            HandlerProperties.SetDisconnectPolicy(page,HandlerDisconnectPolicy.Manual);
            page.Unloaded+=(_,_)=> {if(!Pages.Values.Contains(page) && Shell.Current?.Navigation.NavigationStack.Contains(page)!=true) {page.Handler?.DisconnectHandler();}};
            Pages.Add(route,page);
        }
        return page;
    }
    public static async Task PrepareAsync(IServiceProvider services,IMauiContext context,double width,double height)
    {
        foreach(var route in Routes.Keys)
        {
            var page=Get(route,services);
            _ = page.ToHandler(context);
            ((IView)page).Measure(width,height);
        }
        if(Get("apps",services) is JackiVpn.Mobile.Pages.AppsPage apps) { await apps.PrepareAsync(); }
    }
    public static async Task OpenAsync(string route)
    {
        if(!await Gate.WaitAsync(0)) { return; }
        try
        {
            var shell=Shell.Current;var navigation=shell.Navigation;
            if(navigation.NavigationStack.LastOrDefault()?.GetType()==Routes[route]) { return; }
            if(FocusOverlay.Current is { IsOpen:true } focus) { await focus.CloseForNavigationAsync(); }
            var services=IPlatformApplication.Current!.Services;
            var page=Get(route,services);
            if(navigation.NavigationStack.Contains(page))
            {
                while(navigation.NavigationStack.LastOrDefault()!=page) { await navigation.PopAsync(false); }
                return;
            }
            await navigation.PushAsync(page,false);
        }
        finally { Gate.Release(); }
    }
}
