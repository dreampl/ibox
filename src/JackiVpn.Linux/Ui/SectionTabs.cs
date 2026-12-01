using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static JackiVpn.Linux.Ui.Ui;
namespace JackiVpn.Linux.Ui;
internal static class SectionTabs
{
    public static Control Create(Control body)
    {
        if(body is not StackPanel stack || stack.Children.Count(c=>c.Tag is string)<2) { return new ScrollViewer { Content=body }; }
        var pages=new List<(string Title,StackPanel Body)>(); var intro=new StackPanel { Margin=new Thickness(0,12,0,0) }; StackPanel? current=null;
        foreach(var child in stack.Children.ToArray())
        {
            stack.Children.Remove(child);
            if(child.Tag is string label) { current=new StackPanel { Spacing=16,Margin=new Thickness(0,16,0,16) };pages.Add((label,current)); }
            if(current is null) { intro.Children.Add(child); } else { current.Children.Add(child); }
        }
        var bar=new WrapPanel { Orientation=Orientation.Horizontal }; var host=new ContentControl();var buttons=new List<Button>();
        void Select(int index)
        {
            for(var i=0;i<buttons.Count;i++) { buttons[i].Background=i==index?B(TileBg):Brushes.Transparent;buttons[i].Foreground=B(i==index?Text:Text2); }
            host.Content=new ScrollViewer { Content=pages[index].Body,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        }
        for(var i=0;i<pages.Count;i++)
        {
            var index=i;var button=new Button { Content=pages[i].Title,Padding=new Thickness(16,8),Margin=new Thickness(0,0,6,4),CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(0),FontSize=13 };
            button.Click+=(_,_)=>Select(index);buttons.Add(button);bar.Children.Add(button);
        }
        var root=new DockPanel { Name="SecondaryTabs",Margin=new Thickness(20,0,24,20) };DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);if(intro.Children.Count>0) { DockPanel.SetDock(intro,Dock.Top);root.Children.Add(intro); }root.Children.Add(host);Select(0);return root;
    }
}
