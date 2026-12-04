namespace JackiVpn.Mobile.Controls;

public enum PowerVisual { Idle,Busy,Connected }

public sealed class PowerButton : ContentView,IDrawable
{
    private sealed class Aura : IDrawable
    {
        public void Draw(ICanvas canvas,RectF rect)=>GlobeBackdrop.DrawGlow(canvas,rect.Center.X,rect.Center.Y,Math.Min(rect.Width,rect.Height)*.5f,Color.FromArgb("#3BAAFF").WithAlpha(.35f));
    }
    private readonly GraphicsView _halo=new() {InputTransparent=true,Drawable=new Aura()};
    private global::Android.Animation.ObjectAnimator? _pulse;
    private readonly GraphicsView _canvas=new() { InputTransparent=true };
    private readonly IDispatcherTimer _timer;
    private bool _active=true,_loaded;
    private float _phase;
    private float _ripple=1;
    private PowerVisual _visual;
    private static bool _appVisible=true;
    internal static event EventHandler? VisibilityChanged;
    public event EventHandler? Tapped;
    public static bool AppVisible { get=>_appVisible;set {if(_appVisible==value) {return;}_appVisible=value;VisibilityChanged?.Invoke(null,EventArgs.Empty);} }
    public PowerButton()
    {
        FlowDirection=FlowDirection.LeftToRight;WidthRequest=204;HeightRequest=204;
        _canvas.Drawable=this;Content=new Grid {Children={_halo,_canvas}};
        _halo.Loaded+=(_,_)=>{if(_halo.Handler?.PlatformView is global::Android.Views.View native) native.SetLayerType(global::Android.Views.LayerType.Hardware,null);UpdateTimer();};
        _canvas.Loaded+=(_,_)=>{if(_canvas.Handler?.PlatformView is global::Android.Views.View native) native.SetLayerType(global::Android.Views.LayerType.Hardware,null);};
        _timer=Dispatcher.CreateTimer();_timer.Interval=TimeSpan.FromMilliseconds(33);
        _timer.Tick+=(_,_)=> {_phase+=.06f;_ripple=Math.Min(1,_ripple+.035f);_canvas.Invalidate();if(_ripple>=1 && _visual!=PowerVisual.Busy) UpdateTimer();};
        var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>
        {
            _ripple=0;UpdateTimer();
            Tapped?.Invoke(this,EventArgs.Empty);
            if(!Motion.Reduced) {await this.ScaleToAsync(.97,70,Easing.CubicOut);await this.ScaleToAsync(1,130,Easing.CubicOut);}
        };
        GestureRecognizers.Add(tap);
        Loaded+=(_,_)=> {_loaded=true;VisibilityChanged+=OnVisibility;UpdateTimer();};
        Unloaded+=(_,_)=> {_loaded=false;VisibilityChanged-=OnVisibility;_timer.Stop();StopPulse();};
        SemanticProperties.SetDescription(this,Localization.L.IsPersian?"روشن یا خاموش کردن اتصال":"Connect or disconnect");
    }
    private void OnVisibility(object? sender,EventArgs e)=>UpdateTimer();
    public void SetActive(bool active) {_active=active;UpdateTimer();}
    public void SetState(PowerVisual visual,string accentGradientKey,Color accent,bool animate=true) {if(_visual==visual)return;_visual=visual;_canvas.Invalidate();UpdateTimer();}
    private void UpdateTimer()
    {
        var visible=_loaded && _active && AppVisible && !Motion.Reduced;
        if(visible && (_visual==PowerVisual.Busy || _ripple<1))
        {
            var interval=TimeSpan.FromMilliseconds(Motion.Enhanced?33:66);
            if(_timer.Interval!=interval) _timer.Interval=interval;
            _timer.Start();
        }
        else _timer.Stop();
        if(visible && _pulse is null && _halo.Handler?.PlatformView is global::Android.Views.View native)
        {
            _pulse=global::Android.Animation.ObjectAnimator.OfPropertyValuesHolder(native,
                global::Android.Animation.PropertyValuesHolder.OfFloat("alpha",.3f,.85f)!,
                global::Android.Animation.PropertyValuesHolder.OfFloat("scaleX",.93f,1.04f)!,
                global::Android.Animation.PropertyValuesHolder.OfFloat("scaleY",.93f,1.04f)!);
            _pulse!.SetDuration(2100);_pulse.RepeatCount=global::Android.Animation.ValueAnimator.Infinite;
            _pulse.RepeatMode=global::Android.Animation.ValueAnimatorRepeatMode.Reverse;
            _pulse.Start();
        }
        else if(!visible) StopPulse();
    }
    private void StopPulse() {_pulse?.Cancel();_pulse?.Dispose();_pulse=null;}

    public void Draw(ICanvas canvas,RectF rect)
    {
        var size=Math.Min(rect.Width,rect.Height);var cx=rect.Center.X;var cy=rect.Center.Y;var radius=size*.38f;
        if(_ripple<1)
        {
            canvas.StrokeColor=Rtl.Res("Primary2").WithAlpha((1-_ripple)*.5f);canvas.StrokeSize=2;
            canvas.DrawCircle(cx,cy,radius+_ripple*16);
        }
        var paint=new LinearGradientPaint { StartColor=Color.FromArgb("#67C6FF"),EndColor=Color.FromArgb("#329CEE"),StartPoint=new Point(0,0),EndPoint=new Point(1,1) };
        var bounds=new RectF(cx-radius,cy-radius,radius*2,radius*2);
        canvas.SaveState();canvas.SetFillPaint(paint,bounds);canvas.FillCircle(cx,cy,radius);canvas.RestoreState();
        var markScale=Math.Min(1,size/112);
        canvas.StrokeColor=Color.FromArgb("#06416D");canvas.StrokeSize=4*Math.Max(.7f,markScale);canvas.StrokeLineCap=LineCap.Round;
        var ring=new PathF();
        for(var i=0;i<=90;i++)
        {
            var angle=(float)((-50+i*280.0/90)*Math.PI/180);var x=cx+(float)Math.Cos(angle)*18*markScale;var y=cy+(float)Math.Sin(angle)*18*markScale;
            if(i==0) {ring.MoveTo(x,y);} else {ring.LineTo(x,y);}
        }
        canvas.DrawPath(ring);canvas.DrawLine(cx,cy-25*markScale,cx,cy-5*markScale);
        if(_visual==PowerVisual.Busy)
        {
            for(var i=0;i<32;i++)
            {
                var a=_phase*3+i*.045f;var r=radius+Math.Min(16,size*.09f);
                canvas.StrokeColor=Rtl.Res("Primary2").WithAlpha(i/31f);canvas.StrokeSize=3;
                canvas.DrawLine(cx+MathF.Cos(a)*r,cy+MathF.Sin(a)*r,cx+MathF.Cos(a+.045f)*r,cy+MathF.Sin(a+.045f)*r);
            }
        }
    }
}
