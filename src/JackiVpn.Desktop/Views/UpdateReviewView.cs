using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using JackiVpn.Desktop.ViewModels;

namespace JackiVpn.Desktop.Views;

internal sealed class UpdateReviewView : DockPanel
{
    private readonly UpdateViewModel _vm;
    public static void Show(UpdateViewModel vm) => MainWindow.Current?.OpenDrawer("IBOX · New release",new UpdateReviewView(vm),width:820);
    private UpdateReviewView(UpdateViewModel vm)
    {
        _vm=vm; DataContext=vm;
        var footer=new StackPanel { Margin=new Thickness(0,20,0,0) };
        var progress=new ProgressBar { Maximum=1,Height=5 }; progress.SetBinding(ProgressBar.ValueProperty,new Binding(nameof(vm.Progress)));
        var status=new TextBlock { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8) }; status.SetBinding(TextBlock.TextProperty,new Binding(nameof(vm.Status)));
        var actions=new StackPanel { Orientation=Orientation.Horizontal };
        var install=Action("",vm.InstallCommand,true); install.SetBinding(ContentControl.ContentProperty,new Binding(nameof(vm.ActionTitle))); actions.Children.Add(install);
        actions.Children.Add(Action("Pause download",vm.CancelDownloadCommand)); actions.Children.Add(Action("Later",vm.LaterCommand));
        footer.Children.Add(new TextBlock { Text="Download  →  Verify  →  Back up  →  Install",Margin=new Thickness(0,0,0,10) }); footer.Children.Add(progress); footer.Children.Add(status); footer.Children.Add(actions);
        SetDock(footer,Dock.Bottom); Children.Add(footer);
        var content=new StackPanel();
        var version=new TextBlock { Text=vm.Available?.VersionText??"IBOX",FontSize=64,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,12,0,12) }; version.SetResourceReference(TextBlock.ForegroundProperty,"B.Text"); content.Children.Add(version);
        content.Children.Add(new TextBlock { Text=$"IBOX {vm.CurrentVersion}  →  {vm.Available?.VersionText}",FontSize=19 });
        content.Children.Add(new TextBlock { Text=vm.Source+" · "+vm.SizeText,Margin=new Thickness(0,8,0,20) });
        var languages=new StackPanel { Orientation=Orientation.Horizontal };
        var fa=new Button { Content="فارسی",Margin=new Thickness(0,0,8,0) }; fa.Click+=(_,_)=>{ vm.NotesPersian=true; RenderNotes(); };
        var en=new Button { Content="English" }; en.Click+=(_,_)=>{ vm.NotesPersian=false; RenderNotes(); };
        languages.Children.Add(fa); languages.Children.Add(en); content.Children.Add(languages); content.Children.Add(_notes);
        content.Children.Add(new TextBlock { Text="Your existing settings, accounts and subscriptions stay in their data folder. A local backup is created before the installer starts. OS installation approval may be required.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,24,0,0) });
        Children.Add(new ScrollViewer { Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }); RenderNotes();
    }
    private readonly StackPanel _notes=new() { Margin=new Thickness(0,18,0,0) };
    private void RenderNotes()
    {
        _notes.Children.Clear(); _notes.FlowDirection=_vm.NotesPersian?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
        _notes.Children.Add(new TextBlock { Text=_vm.NotesPersian?"تازه‌های این نسخه":"What changed",FontSize=23,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,14) });
        foreach(var item in _vm.NoteItems) { _notes.Children.Add(new TextBlock { Text=item,TextWrapping=TextWrapping.Wrap,LineHeight=24,Margin=new Thickness(0,0,0,14),FontSize=14 }); }
        if(_vm.NoteItems.Count==0) { _notes.Children.Add(new TextBlock { Text=_vm.NotesPersian?"توضیحی برای این نسخه منتشر نشده است.":"No release notes were published." }); }
    }
    private static Button Action(string label,System.Windows.Input.ICommand command,bool primary=false)
    {
        var button=new Button { Content=label,Command=command,Margin=new Thickness(0,0,8,0),Padding=new Thickness(16,12,16,12) };
        button.SetResourceReference(StyleProperty,primary?"Button.Primary":"Button.Outline"); return button;
    }
}
