using Microsoft.Maui.Controls.Shapes;
using JackiVpn.Mobile.Localization;

namespace JackiVpn.Mobile.Controls;

public sealed class FloatingNavBar : ContentView
{
    private readonly Grid _row=new() { ColumnSpacing=0 };
    private readonly List<(Border Hit,Icon Icon,Label Label)> _items=[];
    private readonly Border _surface;
    private readonly Border _add;
    private readonly (string Icon,string Key)[] _tabs=[("home","Nav_Home"),("servers","Nav_Servers"),("layers","Nav_Subscriptions"),("sliders","Nav_Settings")];
    public int Selected { get; private set; }
    public event EventHandler<int>? SelectedChanged;
    public event EventHandler? AddTapped;
    public event EventHandler? PowerTapped;

    public FloatingNavBar()
    {
        HeightRequest=72;Margin=new Thickness(18,0,18,18);VerticalOptions=LayoutOptions.End;
        _surface=new Border { StrokeShape=new RoundRectangle { CornerRadius=36 },StrokeThickness=1,Padding=new Thickness(8,5),Content=_row,
            Shadow=new Shadow { Brush=new SolidColorBrush(Color.FromArgb("#274A70")),Offset=new Point(0,5),Radius=14,Opacity=.13f } };
        for(var slot=0;slot<5;slot++) {_row.ColumnDefinitions.Add(new ColumnDefinition(slot==2?new GridLength(60):GridLength.Star));}
        _add=new Border {WidthRequest=56,HeightRequest=56,StrokeThickness=0,StrokeShape=new RoundRectangle {CornerRadius=28},TranslationY=-13,Content=new Icon {Name="plus",Size=27,Color=Colors.White},
            Shadow=new Shadow {Brush=new SolidColorBrush(Color.FromArgb("#0078B8")),Offset=new Point(0,4),Radius=9,Opacity=.22f}};
        _add.HorizontalOptions=LayoutOptions.Center;_add.VerticalOptions=LayoutOptions.Start;
        var addTap=new TapGestureRecognizer();addTap.Tapped+=(_,_)=>AddTapped?.Invoke(this,EventArgs.Empty);_add.GestureRecognizers.Add(addTap);
        Content=new Grid {Children={_surface,_add}};
        SemanticProperties.SetDescription(_add,L.IsPersian?"افزودن اشتراک یا کانفیگ":"Add subscription or config");
        for(var i=0;i<_tabs.Length;i++)
        {
            var icon=new Icon { Name=_tabs[i].Icon,Size=23,WidthRequest=26,HeightRequest=26,HorizontalOptions=LayoutOptions.Center,InputTransparent=true };
            var label=new Label { FontSize=10.5,FontFamily="OpenSansSemibold",HorizontalTextAlignment=TextAlignment.Center,MaxLines=1,LineBreakMode=LineBreakMode.TailTruncation,InputTransparent=true };
            label.SetBinding(Label.TextProperty,new Binding($"[{_tabs[i].Key}]",source:L.Instance));
            var hit=new Border { StrokeShape=new RoundRectangle { CornerRadius=25 },StrokeThickness=0,Padding=new Thickness(1,4),
                Content=new VerticalStackLayout { Spacing=3,VerticalOptions=LayoutOptions.Center,InputTransparent=true,Children={icon,label} } };
            var index=i;var tap=new TapGestureRecognizer();tap.Tapped+=(_,_)=>Select(index,true);hit.GestureRecognizers.Add(tap);
            _items.Add((hit,icon,label));_row.Add(hit,i<2?i:i+1);
        }
        RefreshAppearance();
    }
    public void RefreshAppearance()
    {
        _row.FlowDirection=L.Flow;
        _surface.BackgroundColor=Rtl.Res("NavSurface");_surface.Stroke=Rtl.Res("Stroke");
        _add.BackgroundColor=Rtl.Res("Primary2");
        SemanticProperties.SetDescription(_add,L.IsPersian?"افزودن اشتراک یا کانفیگ":"Add subscription or config");
        for(var i=0;i<_items.Count;i++)
        {
            var item=_items[i];var selected=i==Selected;
            item.Hit.BackgroundColor=Colors.Transparent;
            item.Icon.Color=item.Label.TextColor=Rtl.Res(selected?"Primary2":"Text2");
            SemanticProperties.SetDescription(item.Hit,L.Get(_tabs[i].Key));
        }
    }
    public void Select(int index,bool raise,bool animate=true)
    {
        if(index<0 || index>=_items.Count) {return;}
        var changed=Selected!=index;Selected=index;
        if(raise && changed) {SelectedChanged?.Invoke(this,index);}
        RefreshAppearance();
    }
    public void SetPower(PowerVisual visual,string gradientKey,Color accent) { _=PowerTapped;_=AddTapped; }
}
