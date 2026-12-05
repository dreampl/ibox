namespace JackiVpn.Mobile.Controls;

internal sealed class SetupSculpture : GraphicsView,IDrawable
{
    public SetupSculpture() {Drawable=this;InputTransparent=true;}
    public void Draw(ICanvas canvas,RectF rect)
    {
        var r=Math.Min(rect.Width,rect.Height)*.43f;var cx=rect.Center.X;var cy=rect.Center.Y;
        canvas.FillColor=Rtl.Res("PrimarySoft");canvas.FillCircle(cx,cy,r+8);
        var sphere=new RectF(cx-r,cy-r,2*r,2*r);
        canvas.SetFillPaint(new LinearGradientPaint {StartColor=Color.FromArgb("#9BE9FF"),EndColor=Color.FromArgb("#1291DA"),StartPoint=new Point(0,0),EndPoint=new Point(1,1)},sphere);
        canvas.FillCircle(cx,cy,r);
        canvas.SaveState();var clip=new PathF();clip.AppendCircle(cx,cy,r);canvas.ClipPath(clip);
        for(var x=-r+2;x<r-2;x+=r/8)
        {
            var next=Math.Min(r-1,x+r/8);var h=MathF.Sqrt(r*r-x*x);var h2=MathF.Sqrt(r*r-next*next);
            var p=new PathF();p.MoveTo(cx+x,cy-h);
            p.CurveTo(cx+x+r*.12f,cy-h*.35f,cx+x-r*.12f,cy+h*.35f,cx+x,cy+h);
            p.LineTo(cx+next,cy+h2);
            p.CurveTo(cx+next-r*.12f,cy+h2*.35f,cx+next+r*.12f,cy-h2*.35f,cx+next,cy-h2);p.Close();
            canvas.SetFillPaint(new LinearGradientPaint {StartColor=Color.FromArgb("#C4F4FF"),EndColor=Color.FromArgb("#159CC7"),StartPoint=new Point(0,0),EndPoint=new Point(1,0)},new RectF(cx+x-r*.12f,cy-r,next-x+r*.24f,r*2));
            canvas.FillPath(p);
        }
        canvas.RestoreState();
    }
}
