namespace JackiVpn.Mobile;

public partial class AppShell : Shell
{
    private readonly IServiceProvider _services;
    private bool _main;
    public AppShell(IServiceProvider services)
    {
        _services=services;InitializeComponent();
        Navigated+=(_,_)=>Dispatcher.Dispatch(()=>{if(Platform.CurrentActivity is MainActivity activity)activity.ApplyBars();});
        Microsoft.Maui.Controls.Routing.RegisterRoute("apps", typeof(Pages.AppsPage));
        Microsoft.Maui.Controls.Routing.RegisterRoute("ecosystem", typeof(Pages.EcosystemPage));
        Microsoft.Maui.Controls.Routing.RegisterRoute("usage", typeof(Pages.UsagePage));
        Microsoft.Maui.Controls.Routing.RegisterRoute("rules", typeof(Pages.RulesPage));
        Microsoft.Maui.Controls.Routing.RegisterRoute("automations", typeof(Pages.AutomationsPage));
    }    public Task AnimateMainAsync()=>StartupHost.Content is Pages.MainPage main?main.RevealEntryAsync():Task.CompletedTask;
    public void ActivateMain()
    {
        if(_main)return;_main=true;
        StartupHost.ContentTemplate=null;
        StartupHost.Content=_services.GetRequiredService<Pages.MainPage>();
    }

}
