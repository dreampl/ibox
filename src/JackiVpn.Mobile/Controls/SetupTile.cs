using JackiVpn.Domain.Visuals;
using JackiVpn.Mobile.Localization;

namespace JackiVpn.Mobile.Controls;

internal sealed class SetupTile : Grid
{
    public Button Native { get; }
    public SetupGlyph Glyph { get; }
    public void SetSelected(bool selected)
    {
        Native.Background=new SolidColorBrush(Rtl.Res(selected?"PrimarySoft":"Surface2"));
        Native.BorderColor=Rtl.Res("Primary2");Native.BorderWidth=selected?2:0;
        SemanticProperties.SetDescription(Native,(Native.Text??"")+(selected?" · selected":""));
    }
    public SetupTile(Button button, string label, bool reduced, SetupSymbol? visualSymbol = null)
    {
        Native=button; HeightRequest=100; MinimumHeightRequest=72;
        var symbol=visualSymbol ?? SetupSymbols.ForLabel(label);
        Glyph=new SetupGlyph { WidthRequest=30,HeightRequest=30,Reduced=reduced,HorizontalOptions=LayoutOptions.Center };
        var words=new Label { Text=SetupSymbols.CompactLabel(label),TextColor=Rtl.Res("Text"),FontSize=12,HorizontalTextAlignment=TextAlignment.Center,MaxLines=3,LineBreakMode=LineBreakMode.WordWrap };
        button.Text=label; button.TextColor=Colors.Transparent; button.BackgroundColor=Rtl.Res("Surface2"); button.CornerRadius=18;
        button.Background=new SolidColorBrush(Rtl.Res("Surface2")); button.Shadow=new Shadow { Opacity=0 }; button.BorderWidth=0;
        button.Margin=0; button.Padding=0; button.MinimumHeightRequest=0; button.HeightRequest=button.WidthRequest=-1;
        if (label is "Sign in with Telegram" or "ورود با تلگرام")
        {
            button.Background = new SolidColorBrush(Color.FromArgb(Rtl.Res("Text").Red < 0.5f ? "#D8EBFF" : "#204164")); words.TextColor = Rtl.Res("Text");
            words.Text = L.IsPersian ? "ورود با تلگرام\nپیشنهادی" : "Telegram\nSuggested";
        }
        SemanticProperties.SetDescription(button,label);
        Add(button);
        var content = new VerticalStackLayout { Spacing=8,Padding=10,VerticalOptions=LayoutOptions.Center,InputTransparent=true,CascadeInputTransparent=true,Children={Glyph,words} };
        Add(content);
        Loaded += (_,_) => Glyph.Morph(symbol);
        button.Pressed += (_,_) => Glyph.Morph(symbol);
        button.Focused += (_,_) => Glyph.Morph(symbol);
        button.PropertyChanged += (_,e) => { if(e.PropertyName==nameof(Button.IsEnabled)) { Opacity=button.IsEnabled?1:0.45; } };
        SizeChanged += (_,_) =>
        {
            if(Width<=0) { return; }
            if(Math.Abs(HeightRequest-Width)>0.5) { HeightRequest=Width; }
            var compact = Width < 112;
            content.Padding=compact?6:10; content.Spacing=compact?4:8;
            words.FontSize=compact?10.5:13; Glyph.WidthRequest=Glyph.HeightRequest=compact?22:32;
        };
    }
}
