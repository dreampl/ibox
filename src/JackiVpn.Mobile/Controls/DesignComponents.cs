namespace JackiVpn.Mobile.Controls;

public class SurfaceCard : Border
{
    public static readonly BindableProperty IsInsetProperty=BindableProperty.Create(nameof(IsInset),typeof(bool),typeof(SurfaceCard),false,
        propertyChanged:(b,_,_)=>((SurfaceCard)b).ApplyLevel());
    public bool IsInset {get=>(bool)GetValue(IsInsetProperty);set=>SetValue(IsInsetProperty,value);}
    public SurfaceCard()=>ApplyLevel();
    private void ApplyLevel()=>SetDynamicResource(StyleProperty,IsInset?"InsetCard":"Card");
}

public sealed class PageHeading : VerticalStackLayout
{
    private readonly Label _title=new() {MaxLines=1,LineBreakMode=LineBreakMode.TailTruncation};
    private readonly Label _subtitle=new() {MaxLines=1,LineBreakMode=LineBreakMode.TailTruncation,IsVisible=false};
    public static readonly BindableProperty TitleProperty=BindableProperty.Create(nameof(Title),typeof(string),typeof(PageHeading),string.Empty,
        propertyChanged:(b,_,n)=>((PageHeading)b)._title.Text=(string)n);
    public static readonly BindableProperty SubtitleProperty=BindableProperty.Create(nameof(Subtitle),typeof(string),typeof(PageHeading),null,
        propertyChanged:(b,_,n)=> {var h=(PageHeading)b;h._subtitle.Text=(string?)n;h._subtitle.IsVisible=!string.IsNullOrWhiteSpace((string?)n);});
    public string Title {get=>(string)GetValue(TitleProperty);set=>SetValue(TitleProperty,value);}
    public string? Subtitle {get=>(string?)GetValue(SubtitleProperty);set=>SetValue(SubtitleProperty,value);}
    public PageHeading()
    {
        Spacing=3;MinimumHeightRequest=52;VerticalOptions=LayoutOptions.Center;
        _title.SetDynamicResource(Label.StyleProperty,"Title");_subtitle.SetDynamicResource(Label.StyleProperty,"Caption");
        Children.Add(_title);Children.Add(_subtitle);
    }
}
