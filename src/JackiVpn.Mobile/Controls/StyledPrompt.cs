using JackiVpn.Mobile.Localization;

namespace JackiVpn.Mobile.Controls;

internal sealed class StyledPrompt : ContentPage
{
    private readonly TaskCompletionSource<string?> _result=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _closing;
    public Task<string?> Result=>_result.Task;
    public StyledPrompt(string title,string? message,string accept,string cancel,string? placeholder,int maxLength,Keyboard? keyboard,string? initialValue)
    {
        Shell.SetNavBarIsVisible(this,false);FlowDirection=L.Flow;SafeAreaEdges=new Microsoft.Maui.SafeAreaEdges(Microsoft.Maui.SafeAreaRegions.Container);
        SetDynamicResource(BackgroundColorProperty,"Bg");
        InputView input;
        if(keyboard==Keyboard.Url && maxLength>4000) input=LinkEditor(placeholder??message??title,144);
        else
        {
            var entry=new Entry {Placeholder=placeholder,Keyboard=keyboard??Keyboard.Default,MinimumHeightRequest=48,FontSize=14,ReturnType=ReturnType.Done};
            ClearNativeChrome(entry);input=entry;
        }
        input.Text=initialValue??string.Empty;if(maxLength>0)input.MaxLength=maxLength;
        input.FlowDirection=keyboard==Keyboard.Url?FlowDirection.LeftToRight:L.Flow;
        var submit=new Button {Text=accept,Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["Primary"],IsEnabled=!string.IsNullOrWhiteSpace(input.Text)};
        var dismiss=new Button {Text=cancel};
        input.TextChanged+=(_,_)=>submit.IsEnabled=!string.IsNullOrWhiteSpace(input.Text);
        submit.Clicked+=async(_,_)=>await CloseAsync(input.Text);dismiss.Clicked+=async(_,_)=>await CloseAsync(null);
        if(input is Entry text)text.Completed+=async(_,_)=>{if(submit.IsEnabled)await CloseAsync(text.Text);};
        SemanticProperties.SetDescription(input,message??title);
        var buttons=new Grid {ColumnDefinitions={new(GridLength.Star),new(GridLength.Star)},ColumnSpacing=10};buttons.Add(dismiss);buttons.Add(submit,1);
        var field=new Border {Style=(Style)Microsoft.Maui.Controls.Application.Current.Resources["GlassInput"],Padding=new Thickness(12,6),Content=input};
        var form=new VerticalStackLayout {Spacing=16,Children={new PageHeading {Title=title},new Label {Text=message,IsVisible=!string.IsNullOrEmpty(message),FontSize=13,LineBreakMode=LineBreakMode.WordWrap},field}};
        if(keyboard==Keyboard.Url)
        {
            var paste=new Button {Text=L.IsPersian?"چسباندن":"Paste"};
            paste.Clicked+=async(_,_)=>{if(Clipboard.Default.HasText)input.Text=await Clipboard.Default.GetTextAsync();};form.Add(paste);
        }
        form.Add(buttons);
        var viewport=new Grid {SafeAreaEdges=new Microsoft.Maui.SafeAreaEdges(Microsoft.Maui.SafeAreaRegions.Container),Children={new ScrollView {Padding=18,Content=new SurfaceCard {Margin=0,VerticalOptions=LayoutOptions.Start,Content=form}}}};
        KeyboardAvoidance.Attach(viewport);Content=viewport;
    }
    protected override bool OnBackButtonPressed(){_=CloseAsync(null);return true;}
    private async Task CloseAsync(string? value)
    {
        if(_closing)return;_closing=true;
        if(Navigation.ModalStack.Contains(this))await Navigation.PopModalAsync(false);
        _result.TrySetResult(value);
    }
    internal static Editor LinkEditor(string placeholder,double height)
    {
        var editor=new Editor {Placeholder=placeholder,HeightRequest=height,MinimumHeightRequest=height,AutoSize=EditorAutoSizeOption.Disabled,Keyboard=Keyboard.Url,FlowDirection=FlowDirection.LeftToRight,FontSize=14,MaxLength=1_000_000};
        ClearNativeChrome(editor);return editor;
    }
    private static void ClearNativeChrome(InputView input)
    {
        input.HandlerChanged+=(_,_)=>{if(input.Handler?.PlatformView is global::Android.Widget.EditText native){native.BackgroundTintList=global::Android.Content.Res.ColorStateList.ValueOf(global::Android.Graphics.Color.Transparent);native.SetPadding(0,0,0,0);}};
    }
    internal static async Task<string?> ShowAsync(string title,string? message,string? accept,string? cancel,string? placeholder,int maxLength,Keyboard? keyboard,string? initialValue)
    {
        var page=new StyledPrompt(title,message,accept??L.Get("Ok"),cancel??L.Get("Cancel"),placeholder,maxLength,keyboard,initialValue);
        await Shell.Current.Navigation.PushModalAsync(page,false);return await page.Result;
    }
}
