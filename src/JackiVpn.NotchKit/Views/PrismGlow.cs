using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.Desktop.Views;

public sealed class PrismGlow : FrameworkElement
{
    private readonly DispatcherTimer _timer=new() { Interval=TimeSpan.FromMilliseconds(33) };
    private double _time;
    public double FocalPoint { get; set; }=.5;
    private bool _reduced;
    public bool Reduced { get=>_reduced;set { _reduced=value; if(value) {_timer.Stop();InvalidateVisual();} else if(IsLoaded && IsVisible) {_timer.Start();} } }
    public PrismGlow()
    {
        IsHitTestVisible=false;Opacity=.22;
        _timer.Tick+=(_,_)=> { _time+=.033;InvalidateVisual(); };
        Loaded+=(_,_)=> { if(!Reduced && SystemParameters.ClientAreaAnimation) { _timer.Start(); } };
        Unloaded+=(_,_)=>_timer.Stop();
        IsVisibleChanged+=(_,_)=> { if(IsVisible && IsLoaded && !Reduced && SystemParameters.ClientAreaAnimation) { _timer.Start(); } else { _timer.Stop(); } };
    }
    protected override void OnRender(DrawingContext dc)=>Draw(dc,ActualWidth,ActualHeight,Reduced?0:_time,FocalPoint);
    public static void Draw(DrawingContext dc,double width,double height,double time,double focus)
    {
        if(width<=0 || height<=0) { return; }
        var brush=new LinearGradientBrush { StartPoint=new Point(0,0),EndPoint=new Point(1,0) };
        for(var i=0;i<7;i++) { var v=PrismLight.Spectrum[i];brush.GradientStops.Add(new GradientStop(Color.FromArgb(180,(byte)(v>>16),(byte)(v>>8),(byte)v),i/6d)); }
        brush.Freeze();
        for(var band=0;band<7;band++)
        {
            var path=new StreamGeometry();using(var p=path.Open())
            {
                for(var i=0;i<=40;i++) { var x=i/40d;var point=new Point(x*width,PrismLight.Height(x,band,time,focus)*height);if(i==0) {p.BeginFigure(point,true,true);} else {p.LineTo(point,true,false);} }
                for(var i=40;i>=0;i--) { var x=i/40d;p.LineTo(new Point(x*width,(PrismLight.Height(x,band,time,focus)+.085)*height),true,false); }
            }
            dc.DrawGeometry(brush,null,path);
        }
    }
}
