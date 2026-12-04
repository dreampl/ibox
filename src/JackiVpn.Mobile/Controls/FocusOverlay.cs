using Microsoft.Maui.Controls.Shapes;

namespace JackiVpn.Mobile.Controls;

public sealed class FocusOverlay : Grid
{
    private readonly BoxView _shade = new() { Color=Colors.Black, Opacity=0 };
    private readonly Border _card = new() { StrokeThickness=0, StrokeShape=new RoundRectangle { CornerRadius=28 }, Padding=18, Margin=20, VerticalOptions=LayoutOptions.Center };
    private TaskCompletionSource? _closed;
    private TaskCompletionSource? _dismissed;
    private bool _instantClose;
    public static FocusOverlay? Current { get; set; }
    public bool IsOpen => _closed is not null;
    public FocusOverlay()
    {
        IsVisible=false;
        _card.SetDynamicResource(BackgroundProperty,"SurfaceBrush");
        Children.Add(_shade);Children.Add(_card);
        var dismiss=new TapGestureRecognizer();dismiss.Tapped+=(_,_)=>Close();_shade.GestureRecognizers.Add(dismiss);
    }
    public async Task ShowAsync(View content)
    {
        if(IsOpen) { return; }
        var closed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);_closed=closed;_dismissed=new(TaskCreationOptions.RunContinuationsAsynchronously);_instantClose=false;
        var close=new Button { Text=Localization.L.IsPersian?"بستن":"Close", HeightRequest=44, BackgroundColor=Colors.Transparent, TextColor=Rtl.Res("Text2") };
        close.Clicked+=(_,_)=>Close();
        _card.Content=new VerticalStackLayout { Spacing=12, Children={content,close} };
        _card.MaximumHeightRequest=Math.Max(260,Height-48);_card.Opacity=Motion.Reduced?1:0;_card.Scale=Motion.Reduced?1:.82;
        IsVisible=true;
        await Task.WhenAll(_shade.FadeToAsync(.48,Motion.Ms(220)),_card.FadeToAsync(1,Motion.Ms(220)),_card.ScaleToAsync(1,Motion.Ms(340),Easing.CubicOut));
        await closed.Task;
        await Task.WhenAll(_shade.FadeToAsync(0,Motion.Ms(_instantClose?0u:180u)),_card.FadeToAsync(0,Motion.Ms(_instantClose?0u:160u)),_card.ScaleToAsync(.92,Motion.Ms(_instantClose?0u:180u),Easing.CubicIn));
        IsVisible=false;_card.Content=null;_closed=null;_dismissed?.TrySetResult();
    }
    public Task CloseForNavigationAsync() { _instantClose=true;Close();return _dismissed?.Task??Task.CompletedTask; }
    public void Close() => _closed?.TrySetResult();
}

internal static class HoldGesture
{
    public static void Attach(View view, Func<Task> action)
    {
        global::Android.Views.View? native=null;
        global::Android.Views.GestureDetector? detector=null;
        var busy=false;
        async void Held()
        {
            if(busy) { return; } busy=true;
            try { await action(); }
            finally { busy=false; }
        }
        void Touch(object? sender,global::Android.Views.View.TouchEventArgs e) { if(e.Event is { } motion) { detector?.OnTouchEvent(motion); } }
        void Detach() { if(native is not null) { native.Touch-=Touch;native=null; } detector?.Dispose();detector=null; }
        void AttachNative()
        {
            Detach();native=view.Handler?.PlatformView as global::Android.Views.View;
            if(native is null) { return; }
            detector=new global::Android.Views.GestureDetector(native.Context!,new Listener(Held));native.Touch+=Touch;
        }
        view.HandlerChanged+=(_,_)=>AttachNative();view.Loaded+=(_,_)=>AttachNative();view.Unloaded+=(_,_)=>Detach();view.HandlerChanging+=(_,_)=>Detach();
    }
    private sealed class Listener(Action held) : global::Android.Views.GestureDetector.SimpleOnGestureListener
    {
        public override bool OnDown(global::Android.Views.MotionEvent? e)=>true;
        public override void OnLongPress(global::Android.Views.MotionEvent? e)=>held();
    }
}
