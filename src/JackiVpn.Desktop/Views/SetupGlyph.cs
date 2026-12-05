using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.Desktop.Views;

internal sealed class SetupGlyph : FrameworkElement
{
    private (double X,double Y)[] _from = SetupSymbols.Points(SetupSymbol.Brand), _to = SetupSymbols.Points(SetupSymbol.Brand);
    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(nameof(Progress), typeof(double), typeof(SetupGlyph), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));
    private double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty,value); }
    public SetupGlyph() { FlowDirection=FlowDirection.LeftToRight; }
    public bool Reduced { get; set; }
    public void Morph(SetupSymbol symbol)
    {
        var p = Progress;
        for(var i=0;i<_from.Length;i++) { _from[i]=(_from[i].X+(_to[i].X-_from[i].X)*p,_from[i].Y+(_to[i].Y-_from[i].Y)*p); }
        _to = SetupSymbols.Points(symbol); BeginAnimation(ProgressProperty,null); Progress=0;
        if (Reduced || !SystemParameters.ClientAreaAnimation) { Progress=1; return; }
        BeginAnimation(ProgressProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(580)) { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseInOut } });
    }
    protected override void OnRender(DrawingContext dc)
    {
        var geometry = new StreamGeometry(); var p=Progress;
        Point At(int i) => new((_from[i].X+(_to[i].X-_from[i].X)*p)*ActualWidth/24,(_from[i].Y+(_to[i].Y-_from[i].Y)*p)*ActualHeight/24);
        using(var ctx=geometry.Open()) { for(var stroke=0;stroke<SetupSymbols.StrokeCount;stroke++) { if(!SetupSymbols.VisibleStroke(_from,_to,p,stroke)) { continue; } var start=stroke*SetupSymbols.SamplesPerStroke; ctx.BeginFigure(At(start),false,false); for(var i=1;i<SetupSymbols.SamplesPerStroke;i++) { ctx.LineTo(At(start+i),true,true); } } }
        var brush = TryFindResource("B.Text") as Brush ?? Brushes.White;
        dc.DrawGeometry(null,new Pen(brush,2.4) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round, LineJoin=PenLineJoin.Round },geometry);
    }
}
