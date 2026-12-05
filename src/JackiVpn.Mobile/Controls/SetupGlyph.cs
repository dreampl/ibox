using JackiVpn.Domain.Visuals;

namespace JackiVpn.Mobile.Controls;

internal sealed class SetupGlyph : GraphicsView, IDrawable
{
    private (double X,double Y)[] _from=SetupSymbols.Points(SetupSymbol.Brand), _to=SetupSymbols.Points(SetupSymbol.Brand);
    private double _progress=1;
    public bool Reduced { get; set; }
    public SetupGlyph() { FlowDirection=FlowDirection.LeftToRight; Drawable=this; Unloaded += (_,_) => this.AbortAnimation("symbol"); }
    public void Morph(SetupSymbol symbol)
    {
        this.AbortAnimation("symbol");
        for(var i=0;i<_from.Length;i++) { _from[i]=(_from[i].X+(_to[i].X-_from[i].X)*_progress,_from[i].Y+(_to[i].Y-_from[i].Y)*_progress); }
        _to=SetupSymbols.Points(symbol); _progress=Reduced?1:0;
        if(!Reduced) { new Animation(p=> { _progress=p; Invalidate(); },0,1,Easing.CubicInOut).Commit(this,"symbol",Motion.Enhanced?16u:33u,Motion.Enhanced?680u:480u); } Invalidate();
    }
    public void Draw(ICanvas canvas,RectF dirtyRect)
    {
        var path=new PathF();
        PointF At(int i)=>new((float)((_from[i].X+(_to[i].X-_from[i].X)*_progress)*dirtyRect.Width/24),(float)((_from[i].Y+(_to[i].Y-_from[i].Y)*_progress)*dirtyRect.Height/24));
        for(var stroke=0;stroke<SetupSymbols.StrokeCount;stroke++) { if(!SetupSymbols.VisibleStroke(_from,_to,_progress,stroke)) { continue; } var start=stroke*SetupSymbols.SamplesPerStroke; path.MoveTo(At(start)); for(var i=1;i<SetupSymbols.SamplesPerStroke;i++) { path.LineTo(At(start+i)); } }
        canvas.StrokeColor=Rtl.Res("Text"); canvas.StrokeSize=2.4f; canvas.StrokeLineCap=LineCap.Round; canvas.StrokeLineJoin=LineJoin.Round; canvas.DrawPath(path);
    }
}
