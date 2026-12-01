using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using static JackiVpn.Linux.Ui.Ui;
namespace JackiVpn.Linux.Ui;
internal sealed class SyncPage(Shell shell):Page(shell)
{
    private readonly ContentControl _host=new();
    public override string Title=>"Sync devices";
    public override string Glyph=>Icons.Swap;
    protected override Control Build()=>_host;
    public override void OnShown()=>_host.Content=new Border { Padding=new Avalonia.Thickness(20,8,30,30),Child=new SyncDeviceView(Shell) };
}
internal sealed class WorkplacePage(Shell shell):Page(shell)
{
    private readonly UsagePage _networks=new(shell,true);
    public override string Title=>"Workplace";
    public override string Glyph=>Icons.Network;
    protected override bool ScrollContent=>false;
    protected override Control Build()
    {
        var card=Shell.Servers.CompanyVpnCard();var host=new Border { Child=card,Margin=new Avalonia.Thickness(20,8,30,0) };
        EventHandler refresh=(_,_)=>Dispatcher.UIThread.Post(()=>Shell.Servers.CompanyVpnCard());
        S.DualVpn.Changed+=refresh;Track(()=>S.DualVpn.Changed-=refresh);
        var root=new DockPanel();DockPanel.SetDock(host,Dock.Top);root.Children.Add(host);root.Children.Add(_networks);return root;
    }
    public override void OnShown() { Shell.Servers.CompanyVpnCard();_networks.Show(); }
    public override void Reset() { _networks.Reset();base.Reset(); }
}
