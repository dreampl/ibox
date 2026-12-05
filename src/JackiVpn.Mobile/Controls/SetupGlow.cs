using JackiVpn.Domain.Visuals;

namespace JackiVpn.Mobile.Controls;

internal sealed class SetupGlow : Grid
{
    private readonly GradientStop _center = new(Colors.DodgerBlue, 0);
    private readonly GradientStop _edge = new(Colors.Transparent, 1);
    private Color _color = Color.FromArgb("#3B82F6");
    private double _emphasis;
    private double _time;
    private readonly GraphicsView _ribbons=new() { InputTransparent=true };
    public double FocalPoint { get; set; }=.5;
    private sealed class Ribbons(SetupGlow owner) : IDrawable
    {
        public void Draw(ICanvas canvas,RectF rect)=>PrismRibbons.Draw(canvas,rect,Motion.Reduced?0:owner._time,owner.FocalPoint,1+owner._emphasis);
    }
    public SetupGlow()
    {
        InputTransparent = true;
        _ribbons.Drawable=new Ribbons(this);Children.Add(_ribbons);
        HorizontalOptions = LayoutOptions.Fill;
        VerticalOptions = LayoutOptions.Fill;
        Background = new RadialGradientBrush(new GradientStopCollection { _center, _edge }, new Point(0.5, 1.08), 0.85);
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }
    public void Start()
    {
        this.AbortAnimation("glow-pulse");
        if (Motion.Reduced) { Opacity = 0.12; return; }
        var rich = Motion.Enhanced;
        new Animation(t =>
        {
            _time+=rich?.016:.033;_ribbons.Invalidate();
            Opacity = (rich ? 0.20 : 0.12) + (rich ? 0.10 : 0.05) * (0.5 - 0.5 * Math.Cos(t * Math.PI * 2)) + _emphasis * 0.09;
            Scale = rich ? 1 + 0.025 * Math.Sin(t * Math.PI) : 1;
        }).Commit(this, "glow-pulse", rich ? 16u : 33u, 3600, Easing.Linear, repeat: () => !Motion.Reduced && IsVisible);
    }
    public void Select(SetupSymbol symbol)
    {
        FocalPoint=symbol switch { SetupSymbol.Telegram=>.8,SetupSymbol.Sync=>.2,_=>.5 };
        var next = Color.FromArgb(symbol switch
        {
            SetupSymbol.Link => "#14B8A6", SetupSymbol.Sync => "#8B5CF6",
            SetupSymbol.Smart or SetupSymbol.Check => "#22C55E", SetupSymbol.Light => "#F59E0B",
            SetupSymbol.Dark => "#6366F1", SetupSymbol.Language => "#06B6D4",
            SetupSymbol.Later or SetupSymbol.Back => "#64748B", _ => "#3B82F6",
        });
        this.AbortAnimation("glow-color");
        var before = _color;
        void Set(double t)
        {
            _color = Color.FromRgba(before.Red + (next.Red - before.Red) * t, before.Green + (next.Green - before.Green) * t, before.Blue + (next.Blue - before.Blue) * t, 1);
            _center.Color = _color;
            _edge.Color = _color.WithAlpha(0);
            _emphasis = Math.Sin(t * Math.PI);_ribbons.Invalidate();
        }
        if (Motion.Reduced) { Set(1); return; }
        new Animation(Set).Commit(this, "glow-color", 33, 700, Easing.CubicInOut);
    }
    public void Stop()
    {
        this.AbortAnimation("glow-pulse"); this.AbortAnimation("glow-color");
        _emphasis = 0; Scale = 1;
    }
}
