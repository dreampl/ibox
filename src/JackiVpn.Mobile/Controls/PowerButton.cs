namespace JackiVpn.Mobile.Controls;

public enum PowerVisual { Idle,Busy,Connected }

public sealed class PowerButton : ContentView,IDrawable
{
    private readonly GraphicsView _canvas=new() { InputTransparent=true };
    private readonly IDispatcherTimer _timer;
    private bool _active=true,_loaded;
    private float _phase;
    private PowerVisual _visual;
    private static bool _appVisible=true;
    private static event EventHandler? VisibilityChanged;
    public event EventHandler? Tapped;
    public static bool AppVisible { get=>_appVisible;set {if(_appVisible==value) {return;}_appVisible=value;VisibilityChanged?.Invoke(null,EventArgs.Empty);} }
    public PowerButton()
    {
        FlowDirection=FlowDirection.LeftToRight;WidthRequest=204;HeightRequest=204;
        _canvas.Drawable=this;Content=_canvas;
        _timer=Dispatcher.CreateTimer();_timer.Interval=TimeSpan.FromMilliseconds(33);
        _timer.Tick+=(_,_)=> {_phase+=.025f;_canvas.Invalidate();};
        var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>
        {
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
        if(_loaded && _active && AppVisible && !Motion.Reduced && (_visual==PowerVisual.Busy || Motion.Enhanced)) {_timer.Start();} else {_timer.Stop();}
    }
    public void Draw(ICanvas canvas,RectF rect)
    {
        var size=Math.Min(rect.Width,rect.Height);var cx=rect.Center.X;var cy=rect.Center.Y;var radius=size*.405f;
        var light=Rtl.Res("Text").Red<.5f;
        canvas.FillColor=Color.FromArgb(light?"#E1F1FC":"#17334C");canvas.FillCircle(cx,cy,radius+10);
        var alpha=_visual==PowerVisual.Idle?.66f:1f;
        var paint=new LinearGradientPaint { StartColor=Color.FromArgb("#70DFFF").WithAlpha(alpha),EndColor=Color.FromArgb("#0798EC").WithAlpha(alpha),StartPoint=new Point(0,0),EndPoint=new Point(1,1) };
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
        canvas.StrokeColor=Colors.White.WithAlpha(.32f);canvas.StrokeSize=1.5f;canvas.DrawCircle(cx,cy,radius-3);
        canvas.StrokeColor=Colors.White;canvas.StrokeSize=4;canvas.StrokeLineCap=LineCap.Round;
        var ring=new PathF();
        for(var i=0;i<=90;i++)
        {
            var angle=(float)((-50+i*280.0/90)*Math.PI/180);var x=cx+(float)Math.Cos(angle)*18;var y=cy+(float)Math.Sin(angle)*18;
            if(i==0) {ring.MoveTo(x,y);} else {ring.LineTo(x,y);}
        }
        canvas.DrawPath(ring);canvas.DrawLine(cx,cy-25,cx,cy-5);
        if(_visual==PowerVisual.Busy)
        {
            for(var i=0;i<32;i++)
            {
                var a=_phase*3+i*.045f;var r=radius+16;
                canvas.StrokeColor=Rtl.Res("Primary2").WithAlpha(i/31f);canvas.StrokeSize=3;
                canvas.DrawLine(cx+MathF.Cos(a)*r,cy+MathF.Sin(a)*r,cx+MathF.Cos(a+.045f)*r,cy+MathF.Sin(a+.045f)*r);
            }
        }
    }
}
