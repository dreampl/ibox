using JackiVpn.Mobile.ViewModels;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;

namespace JackiVpn.Mobile.Views;

public partial class SettingsView : ContentView
{
    public SettingsView(SettingsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        BuildCategories();
    }
    private void BuildCategories()
    {
        var scroll=(ScrollView)Content!;
        var groups=SettingsContent.Children.OfType<SettingGroup>().ToArray();
        if(groups.Length!=9) {return;}
        var heading=(View)SettingsContent.Children[0];SettingsContent.Children.Remove(heading);
        foreach(var group in groups) {SettingsContent.Children.Remove(group);}
        var appearance=new SettingGroup {Header=L.IsPersian?"ظاهر و زبان":"Appearance & language"};
        foreach(var row in groups[0].Rows.OfType<SettingRow>().Where(r=>r.Icon is "sun" or "language" or "sparkle").ToArray())
        {groups[0].Rows.Remove(row);appearance.Rows.Add(row);}
        var sections=new[]
        {
            new VerticalStackLayout {Children={appearance}},
            new VerticalStackLayout {Children={groups[0],groups[1],groups[2],groups[3]}},
            new VerticalStackLayout {Children={groups[4],groups[5]}},
            new VerticalStackLayout {Children={groups[6],groups[7],groups[8]}},
        };
        foreach(var section in sections) {section.IsVisible=false;SettingsContent.Children.Add(section);}
        sections[0].IsVisible=true;
        var categories=new SegmentedControl {Margin=new Thickness(20,0,20,4),Items=L.IsPersian?new[]{"ظاهر","اتصال","ابزارها","حساب"}:new[]{"Appearance","Connection","Tools","Account"}};
        categories.PropertyChanged+=(_,e)=> {if(e.PropertyName==nameof(SegmentedControl.SelectedIndex)) {for(var i=0;i<sections.Length;i++) {sections[i].IsVisible=i==categories.SelectedIndex;}_=scroll.ScrollToAsync(0,0,false);}};
        Content=null;
        heading.Margin=new Thickness(22,8,22,0);
        var root=new Grid {RowDefinitions={new(GridLength.Auto),new(GridLength.Auto),new(GridLength.Star)},RowSpacing=8};
        root.Add(heading,0,0);root.Add(categories,0,1);root.Add(scroll,0,2);Content=root;
    }
}
