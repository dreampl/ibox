using JackiVpn.Domain.Visuals;
using Microsoft.Maui.Graphics;

namespace JackiVpn.Mobile.Controls;

internal static class PrismRibbons
{
    private static readonly LinearGradientPaint Paint = new(PrismLight.Spectrum.Select((v,i)=>new PaintGradientStop(i/6f,Color.FromRgba((byte)(v>>16),(byte)(v>>8),(byte)v,(byte)255))).ToArray(),new Point(0,0),new Point(1,0));
    public static void Draw(ICanvas canvas,RectF rect,double time,double focus,double strength=1)
    {
        canvas.SaveState();canvas.Alpha=(float)(.25*strength);
        canvas.SetFillPaint(Paint,rect);
        for(var band=0;band<7;band++)
        {
            var path=new PathF();
            for(var i=0;i<=40;i++) { var x=i/40d;var p=new PointF((float)(x*rect.Width),(float)(PrismLight.Height(x,band,time,focus)*rect.Height));if(i==0) {path.MoveTo(p);} else {path.LineTo(p);} }
            for(var i=40;i>=0;i--) { var x=i/40d;path.LineTo((float)(x*rect.Width),(float)((PrismLight.Height(x,band,time,focus)+.085)*rect.Height)); }
            path.Close();canvas.FillPath(path);
        }
        canvas.RestoreState();
    }
}
