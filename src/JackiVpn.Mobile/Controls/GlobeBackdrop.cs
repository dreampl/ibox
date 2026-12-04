using JackiVpn.Domain.Visuals;

namespace JackiVpn.Mobile.Controls;

public sealed class GlobeBackdrop : GraphicsView, IDrawable
{
    private readonly record struct GlobePoint(float X, float Y, float Z);
    private static readonly GlobePoint[] Land = BuildLand();
    private readonly ConnectionGlobeMotion _motion = new();
    private readonly IDispatcherTimer _timer;
    private bool _loaded, _active = true;
    private Point _center;

    public GlobeBackdrop()
    {
        Drawable = this; InputTransparent = true; FlowDirection = FlowDirection.LeftToRight;
        _timer = Dispatcher.CreateTimer();
        _timer.Tick += (_, _) => { Invalidate(); UpdateTimer(); };
        Loaded += (_, _) => { _loaded = true; PowerButton.VisibilityChanged += Visibility; UpdateTimer(); };
        Unloaded += (_, _) => { _loaded = false; PowerButton.VisibilityChanged -= Visibility; _timer.Stop(); };
    }
    private static GlobePoint Coordinate(double latitude, double longitude)
    {
        var lat = latitude * Math.PI / 180; var lon = longitude * Math.PI / 180;
        return new((float)(Math.Cos(lat) * Math.Sin(lon)), (float)Math.Sin(lat), (float)(Math.Cos(lat) * Math.Cos(lon)));
    }
    private static GlobePoint[] BuildLand()
    {
        var points = new List<GlobePoint>();
        for (var y = 0; y < WorldMap.Rows; y++)
            for (var x = 0; x < WorldMap.Columns; x++)
                if (WorldMap.IsLand(x, y)) points.Add(Coordinate(WorldMap.TopLatitude - y * WorldMap.CellDegrees, -180 + (x + .5) * WorldMap.CellDegrees));
        return points.ToArray();
    }
    private void Visibility(object? sender, EventArgs e) => UpdateTimer();
    public void SetActive(bool active) { _active = active; UpdateTimer(); }
    public void SetCenter(Point center) { _center = center; Invalidate(); }
    public void SetState(PowerVisual visual, string? country)
    {
        var state = visual switch { PowerVisual.Busy => ConnectionGlobeState.Connecting, PowerVisual.Connected => ConnectionGlobeState.Connected, _ => ConnectionGlobeState.Idle };
        _motion.SetState(state, country, Environment.TickCount64);
        Invalidate(); UpdateTimer();
    }
    private void UpdateTimer()
    {
        _timer.Interval = TimeSpan.FromMilliseconds(Motion.Enhanced ? 33 : 66);
        if (_loaded && _active && PowerButton.AppVisible && !Motion.Reduced &&
            (_motion.State != ConnectionGlobeState.Idle || _motion.IsTransitioning(Environment.TickCount64))) _timer.Start();
        else _timer.Stop();
    }
    public void Draw(ICanvas canvas, RectF rect)
    {
        if (_center.Y <= 0) return;
        var now = Environment.TickCount64;
        var reduced = Motion.Reduced;
        var frame = _motion.Sample(now, reduced);
        var phase = reduced ? 0 : now / 1000d;
        var pulse = reduced ? .5f : (float)(Math.Sin(phase * 1.65) + 1) / 2;
        var glow = (float)frame.Glow;
        var cx = (float)_center.X; var cy = (float)_center.Y;
        var radius = rect.Width * .46f * (float)frame.Zoom;
        var color = Rtl.Res("Primary2");
        for (var ring = 30; ring > 0; ring--)
        {
            canvas.FillColor = color.WithAlpha(.0018f + glow * (.0018f + pulse * .0015f));
            canvas.FillCircle(cx, cy, radius * (.65f + ring * .022f));
        }
        var lat = frame.Latitude * Math.PI / 180; var lon = frame.Longitude * Math.PI / 180;
        var sinLat = (float)Math.Sin(lat); var cosLat = (float)Math.Cos(lat);
        var sinLon = (float)Math.Sin(lon); var cosLon = (float)Math.Cos(lon);
        GlobePoint Project(GlobePoint p)
        {
            var z = p.X * sinLon + p.Z * cosLon;
            return new(p.X * cosLon - p.Z * sinLon, sinLat * z - cosLat * p.Y, sinLat * p.Y + cosLat * z);
        }
        foreach (var point in Land)
        {
            var p = Project(point); if (p.Z <= 0) continue;
            canvas.FillColor = color.WithAlpha(.025f + (.15f + glow * .07f) * p.Z * p.Z);
            canvas.FillCircle(cx + p.X * radius, cy + p.Y * radius, .8f + .45f * p.Z);
        }
        if (_motion.State == ConnectionGlobeState.Connecting && !reduced)
        {
            // A wide travelling light follows the globe rather than drawing a loading ring around the button.
            for (var i = 0; i < 42; i++)
            {
                var angle = phase * .65 + i * .018;
                var next = angle + .019;
                canvas.StrokeColor = color.WithAlpha(glow * i / 42f * .3f); canvas.StrokeSize = 1.6f;
                canvas.DrawLine(cx + (float)Math.Cos(angle) * radius, cy + (float)Math.Sin(angle) * radius,
                    cx + (float)Math.Cos(next) * radius, cy + (float)Math.Sin(next) * radius);
            }
            var wave = (float)((phase * .3) % 1);
            canvas.StrokeColor = color.WithAlpha((1 - wave) * glow * .1f); canvas.StrokeSize = 1;
            canvas.DrawCircle(cx, cy, radius * (.55f + wave * .7f));
        }
        if (_motion.Target is not { } target) return;
        var pin = Project(Coordinate(target.Latitude, target.Longitude)); if (pin.Z <= .05f) return;
        var x = cx + pin.X * radius; var y = cy + pin.Y * radius;
        var visibility = Math.Clamp((float)frame.Progress * 2, 0, 1) * Math.Clamp(pin.Z * 4, 0, 1);
        for (var ring = 16; ring > 0; ring--)
        {
            canvas.FillColor = color.WithAlpha(visibility * (.005f + pulse * .004f));
            canvas.FillCircle(x, y, 7 + ring * (1.3f + pulse * .8f));
        }
        canvas.StrokeColor = color.WithAlpha(visibility * (.18f + pulse * .15f)); canvas.StrokeSize = 1.5f;
        canvas.DrawCircle(x, y, 8 + 7 * pulse);
        canvas.FillColor = color.WithAlpha(visibility); canvas.FillCircle(x, y, 3.5f);
    }
}
