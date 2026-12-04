using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.Linux.Ui;

internal sealed class SetupGlyph : Control
{
    private (double X,double Y)[] _from = SetupSymbols.Points(SetupSymbol.Brand), _to = SetupSymbols.Points(SetupSymbol.Brand);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private long _start;
    private double _progress=1;
    public bool Reduced { get; set; }
    public SetupGlyph()
    {
        FlowDirection=Avalonia.Media.FlowDirection.LeftToRight;
        _timer.Tick += (_,_) => { var t=Math.Clamp((Environment.TickCount64-_start)/580d,0,1); _progress=t*t*(3-2*t); InvalidateVisual(); if(t>=1) { _timer.Stop(); } };
        DetachedFromVisualTree += (_,_) => _timer.Stop();
    }
    public void Morph(SetupSymbol symbol)
    {
        for(var i=0;i<_from.Length;i++) { _from[i]=(_from[i].X+(_to[i].X-_from[i].X)*_progress,_from[i].Y+(_to[i].Y-_from[i].Y)*_progress); }
        _to=SetupSymbols.Points(symbol); _progress=Reduced?1:0; _start=Environment.TickCount64;
        if(!Reduced) { _timer.Start(); } InvalidateVisual();
    }
    public override void Render(DrawingContext dc)
    {
        var geometry=new StreamGeometry();
        Point At(int i)=>new((_from[i].X+(_to[i].X-_from[i].X)*_progress)*Bounds.Width/24,(_from[i].Y+(_to[i].Y-_from[i].Y)*_progress)*Bounds.Height/24);
        using(var ctx=geometry.Open()) { for(var stroke=0;stroke<SetupSymbols.StrokeCount;stroke++) { if(!SetupSymbols.VisibleStroke(_from,_to,_progress,stroke)) { continue; } var start=stroke*SetupSymbols.SamplesPerStroke; ctx.BeginFigure(At(start),false); for(var i=1;i<SetupSymbols.SamplesPerStroke;i++) { ctx.LineTo(At(start+i)); } ctx.EndFigure(false); } }
        dc.DrawGeometry(null,new Pen(Ui.B(Ui.Text),2.4,lineCap:PenLineCap.Round,lineJoin:PenLineJoin.Round),geometry);
    }
}
