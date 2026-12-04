namespace JackiVpn.Mobile.Controls;

public enum PowerVisual { Idle,Busy,Connected }

public sealed class PowerButton : ContentView,IDrawable
{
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
        _canvas.Drawable=this;Content=_canvas;
        _timer=Dispatcher.CreateTimer();_timer.Interval=TimeSpan.FromMilliseconds(33);
        _timer.Tick+=(_,_)=> {_phase+=.06f;_ripple=Math.Min(1,_ripple+.035f);_canvas.Invalidate();UpdateTimer();};
        var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>
        {
            _ripple=0;UpdateTimer();
            Tapped?.Invoke(this,EventArgs.Empty);
            if(!Motion.Reduced) {await this.ScaleToAsync(.97,70,Easing.CubicOut);await this.ScaleToAsync(1,130,Easing.CubicOut);}
        };
        GestureRecognizers.Add(tap);
        Loaded+=(_,_)=> {_loaded=true;VisibilityChanged+=OnVisibility;UpdateTimer();};
        Unloaded+=(_,_)=> {_loaded=false;VisibilityChanged-=OnVisibility;_timer.Stop();};
        SemanticProperties.SetDescription(this,Localization.L.IsPersian?"روشن یا خاموش کردن اتصال":"Connect or disconnect");
    }
    private void OnVisibility(object? sender,EventArgs e)=>UpdateTimer();
    public void SetActive(bool active) {_active=active;UpdateTimer();}
    public void SetState(PowerVisual visual,string accentGradientKey,Color accent,bool animate=true) {_visual=visual;_canvas.Invalidate();UpdateTimer();}
    private void UpdateTimer()
    {
        if(_loaded && _active && AppVisible && !Motion.Reduced) {_timer.Interval=TimeSpan.FromMilliseconds(Motion.Enhanced || _visual==PowerVisual.Busy?33:66);_timer.Start();} else {_timer.Stop();}
    }
    public void Draw(ICanvas canvas,RectF rect)
    {
        var size=Math.Min(rect.Width,rect.Height);var cx=rect.Center.X;var cy=rect.Center.Y;var radius=size*.38f;
        var breath=_timer.IsRunning?(MathF.Sin(_phase*1.4f)+1)/2:.4f;
        for(var i=12;i>0;i--)
        {
            canvas.FillColor=Rtl.Res("Primary2").WithAlpha(.006f+breath*.006f);
            canvas.FillCircle(cx,cy,radius+i*(.7f+breath*.6f));
        }
        if(_ripple<1)
        {
            canvas.StrokeColor=Rtl.Res("Primary2").WithAlpha((1-_ripple)*.5f);canvas.StrokeSize=2;
            canvas.DrawCircle(cx,cy,radius+_ripple*16);
        }
        var paint=new LinearGradientPaint { StartColor=Color.FromArgb("#67C6FF"),EndColor=Color.FromArgb("#329CEE"),StartPoint=new Point(0,0),EndPoint=new Point(1,1) };
        var bounds=new RectF(cx-radius,cy-radius,radius*2,radius*2);
        canvas.SetFillPaint(paint,bounds);canvas.FillCircle(cx,cy,radius);
        canvas.SaveState();var clip=new PathF();clip.AppendCircle(cx,cy,radius-3);canvas.ClipPath(clip);
        canvas.StrokeColor=Colors.White.WithAlpha(.17f);canvas.StrokeSize=1;
        for(var band=-3;band<=3;band++)
        {
            var path=new PathF();
            for(var y=-radius;y<=radius;y+=3)
            {
                var x=cx+band*27+(float)Math.Sin(y/44+band*.55+(_timer.IsRunning?_phase*.35:0))*15;
                if(y==-radius) {path.MoveTo(x,cy+y);} else {path.LineTo(x,cy+y);}
            }
            canvas.DrawPath(path);
        }
        canvas.RestoreState();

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
