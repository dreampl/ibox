using JackiVpn.Domain.Visuals;

namespace JackiVpn.Mobile.Controls;

public enum PowerVisual { Idle,Busy,Connected }

public sealed class PowerButton : ContentView,IDrawable
{
    private sealed class Aura(PowerButton owner) : IDrawable
    {
        public void Draw(ICanvas canvas,RectF rect)=>GlobeBackdrop.DrawGlow(canvas,rect.Center.X,rect.Center.Y,Math.Min(rect.Width,rect.Height)*.5f,owner._shadow.WithAlpha(.35f));
    }
    private readonly GraphicsView _halo=new() {InputTransparent=true};
    private global::Android.Animation.ObjectAnimator? _pulse;
    private readonly GraphicsView _canvas=new() { InputTransparent=true };
    private readonly IDispatcherTimer _timer;
    private bool _active=true,_loaded,_pulsePlayed;
    private readonly ParticleMorph _particles=new(72);
    private static readonly long Epoch=Environment.TickCount64;
    private double _particleTime,_glyphProgress;
    private long _glyphStarted;
    private bool _glyphAnimating;
    private float _ripple=1;
    private PowerVisual _visual;
    private string? _accentKey;
    private Color _face=Color.FromArgb("#1B2028"),_ink=Colors.White,_shadow=Colors.Black;
    private static bool _appVisible=true;
    internal static event EventHandler? VisibilityChanged;
    public event EventHandler? Tapped;
    public static bool AppVisible { get=>_appVisible;set {if(_appVisible==value) {return;}_appVisible=value;VisibilityChanged?.Invoke(null,EventArgs.Empty);} }
    public PowerButton()
    {
        FlowDirection=FlowDirection.LeftToRight;WidthRequest=204;HeightRequest=204;
        _particles.SetOutline(ParticleOutlines.Check(32));
        _halo.Drawable=new Aura(this);_canvas.Drawable=this;Content=new Grid {Children={_halo,_canvas}};
        _halo.Loaded+=(_,_)=>{if(_halo.Handler?.PlatformView is global::Android.Views.View native) native.SetLayerType(global::Android.Views.LayerType.Hardware,null);UpdateTimer();};
        _canvas.Loaded+=(_,_)=>{if(_canvas.Handler?.PlatformView is global::Android.Views.View native) native.SetLayerType(global::Android.Views.LayerType.Hardware,null);};
        _timer=Dispatcher.CreateTimer();_timer.Interval=TimeSpan.FromMilliseconds(33);
        _timer.Tick+=(_,_)=> {_particleTime=(Environment.TickCount64-Epoch)/1000d;AdvanceGlyph();_ripple=Math.Min(1,_ripple+.035f);_canvas.Invalidate();if(_ripple>=1 && _visual!=PowerVisual.Busy && !_glyphAnimating) UpdateTimer();};
        var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>
        {
            _ripple=0;_pulsePlayed=false;StopPulse();UpdateTimer();
            Tapped?.Invoke(this,EventArgs.Empty);
            if(!Motion.Reduced) {await this.ScaleToAsync(.97,70,Easing.CubicOut);await this.ScaleToAsync(1,130,Easing.CubicOut);}
        };
        GestureRecognizers.Add(tap);
        Loaded+=(_,_)=> {_loaded=true;VisibilityChanged+=OnVisibility;UpdateTimer();};
        Unloaded+=(_,_)=> {_loaded=false;VisibilityChanged-=OnVisibility;_timer.Stop();StopPulse();};
        SemanticProperties.SetDescription(this,Localization.L.IsPersian?"روشن یا خاموش کردن اتصال":"Connect or disconnect");
    }
    private void OnVisibility(object? sender,EventArgs e) {if(AppVisible)_pulsePlayed=false;UpdateTimer();}
    public void SetActive(bool active) {if(_active==active)return;_active=active;if(active)_pulsePlayed=false;UpdateTimer();}
    public void SetState(PowerVisual visual,string accentGradientKey,Color accent,bool animate=true) {if(_visual==visual && _accentKey==accentGradientKey)return;var previous=_visual;_visual=visual;_accentKey=accentGradientKey;
        if(visual==PowerVisual.Connected && previous!=PowerVisual.Connected)
        {
            _glyphStarted=Environment.TickCount64;_glyphAnimating=animate && !Motion.Reduced;_glyphProgress=_glyphAnimating?0:1;
        }
        else if(visual!=PowerVisual.Connected){_glyphAnimating=false;_glyphProgress=0;}
        (_face,_ink)=visual==PowerVisual.Connected?accentGradientKey switch
        {
            "EcoGradient"=>(Color.FromArgb("#3DDC97"),Color.FromArgb("#064E35")),
            "StreamingGradient"=>(Color.FromArgb("#E33E7B"),Colors.White),
            "GamingGradient"=>(Color.FromArgb("#FF925B"),Color.FromArgb("#562208")),
            _=>(Color.FromArgb("#67C6FF"),Color.FromArgb("#06416D"))
        }:(Color.FromArgb(visual==PowerVisual.Idle?"#1B2028":"#223D58"),Colors.White);
        _shadow=visual==PowerVisual.Idle?Colors.Black:_face;_halo.Invalidate();_pulsePlayed=false;StopPulse();_canvas.Invalidate();UpdateTimer();}
    private void UpdateTimer()
    {
        if(AdvanceGlyph())_canvas.Invalidate();
        if(Motion.Reduced){_glyphAnimating=false;_glyphProgress=_visual==PowerVisual.Connected?1:0;_canvas.Invalidate();}
        var visible=_loaded && _active && AppVisible && !Motion.Reduced;
        if(visible && (_visual==PowerVisual.Busy || _ripple<1 || _glyphAnimating))
        {
            var interval=TimeSpan.FromMilliseconds(Motion.Enhanced?33:66);
            if(_timer.Interval!=interval) _timer.Interval=interval;
            _timer.Start();
        }
        else _timer.Stop();
        if(visible && !_pulsePlayed && _pulse is null && _halo.Handler?.PlatformView is global::Android.Views.View native)
        {
            _pulsePlayed=true;
            _pulse=global::Android.Animation.ObjectAnimator.OfPropertyValuesHolder(native,
                global::Android.Animation.PropertyValuesHolder.OfFloat("alpha",.3f,.85f,.35f)!,
                global::Android.Animation.PropertyValuesHolder.OfFloat("scaleX",.93f,1.04f,.96f)!,
                global::Android.Animation.PropertyValuesHolder.OfFloat("scaleY",.93f,1.04f,.96f)!);
            _pulse!.SetDuration(2100);_pulse.RepeatCount=0;
            _pulse.RepeatMode=global::Android.Animation.ValueAnimatorRepeatMode.Reverse;
            _pulse.Start();
        }
        else if(!visible) StopPulse();
    }
    private bool AdvanceGlyph()
    {
        if(!_glyphAnimating)return false;
        var previous=_glyphProgress;
        _glyphProgress=Math.Clamp((Environment.TickCount64-_glyphStarted)/900d,0,1);
        if(_glyphProgress>=1)_glyphAnimating=false;
        return previous!=_glyphProgress;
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
        var paint=new LinearGradientPaint { StartColor=_face,EndColor=Color.FromRgb(_face.Red*.84f,_face.Green*.84f,_face.Blue*.84f),StartPoint=new Point(0,0),EndPoint=new Point(1,1) };
        var bounds=new RectF(cx-radius,cy-radius,radius*2,radius*2);
        canvas.SaveState();canvas.SetFillPaint(paint,bounds);canvas.FillCircle(cx,cy,radius);canvas.RestoreState();
        if(_visual!=PowerVisual.Idle)
        {
            var glyph=size*.48f;
            var progress=_visual==PowerVisual.Connected?(Motion.Reduced?1:_glyphProgress):0;
            _particles.Compute(Motion.Reduced?0:_particleTime,progress,glyph);
            for(var i=0;i<_particles.Count;i++)
            {
                canvas.FillColor=_ink.WithAlpha((float)_particles.Alpha[i]);
                canvas.FillCircle(cx-glyph/2+(float)_particles.X[i],cy-glyph/2+(float)_particles.Y[i],(float)(_particles.Radius[i]*(1-.6*progress)));
            }
            return;
        }
        var markScale=Math.Min(1,size/112);
        canvas.StrokeColor=_ink;canvas.StrokeSize=4*Math.Max(.7f,markScale);canvas.StrokeLineCap=LineCap.Round;
        var ring=new PathF();
        for(var i=0;i<=90;i++)
        {
            var angle=(float)((-50+i*280.0/90)*Math.PI/180);var x=cx+(float)Math.Cos(angle)*18*markScale;var y=cy+(float)Math.Sin(angle)*18*markScale;
            if(i==0) {ring.MoveTo(x,y);} else {ring.LineTo(x,y);}
        }
        canvas.DrawPath(ring);canvas.DrawLine(cx,cy-25*markScale,cx,cy-5*markScale);
    }
}
