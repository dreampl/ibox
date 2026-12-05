using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.Linux.Ui;

internal sealed class PrismGlow : Control
{
    private readonly DispatcherTimer _timer=new() { Interval=TimeSpan.FromMilliseconds(33) };
    private double _time;
    public double FocalPoint { get; set; }=.5;
    private bool _reduced,_attached;
    public bool Reduced { get=>_reduced;set { _reduced=value;if(value) {_timer.Stop();InvalidateVisual();} else if(_attached && IsVisible) {_timer.Start();} } }
    public PrismGlow()
    {
        IsHitTestVisible=false;Opacity=.22;
        _timer.Tick+=(_,_)=> { _time+=.033;InvalidateVisual(); };
        AttachedToVisualTree+=(_,_)=> { _attached=true;if(!Reduced) { _timer.Start(); } };
        DetachedFromVisualTree+=(_,_)=> { _attached=false;_timer.Stop(); };
        PropertyChanged+=(_,e)=> { if(e.Property==IsVisibleProperty) { if(IsVisible && _attached && !Reduced) {_timer.Start();} else {_timer.Stop();} } };
    }
    public override void Render(DrawingContext dc)=>Draw(dc,Bounds.Width,Bounds.Height,Reduced?0:_time,FocalPoint);
    internal static void Draw(DrawingContext dc,double width,double height,double time,double focus)
    {
        if(width<=0 || height<=0) { return; }
        var brush=new LinearGradientBrush { StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),EndPoint=new RelativePoint(1,0,RelativeUnit.Relative) };
        for(var i=0;i<7;i++) { var v=PrismLight.Spectrum[i];brush.GradientStops.Add(new GradientStop(Color.FromArgb(180,(byte)(v>>16),(byte)(v>>8),(byte)v),i/6d)); }
        for(var band=0;band<7;band++)
        {
            var path=new StreamGeometry();using(var p=path.Open())
            {
                for(var i=0;i<=40;i++) { var x=i/40d;var point=new Point(x*width,PrismLight.Height(x,band,time,focus)*height);if(i==0) {p.BeginFigure(point,true);} else {p.LineTo(point);} }
                for(var i=40;i>=0;i--) { var x=i/40d;p.LineTo(new Point(x*width,(PrismLight.Height(x,band,time,focus)+.085)*height)); }p.EndFigure(true);
            }
            dc.DrawGeometry(brush,null,path);
        }
    }
}
