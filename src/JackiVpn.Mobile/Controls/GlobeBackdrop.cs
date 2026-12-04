using JackiVpn.Domain.Visuals;

namespace JackiVpn.Mobile.Controls;

public sealed class GlobeBackdrop : GraphicsView, IDrawable
{
    private static readonly (double Lat, double Lon)[] Land = BuildLand();
    private readonly IDispatcherTimer _timer;
    private bool _loaded, _active = true;
    private double _latitude = 18, _longitude = 12, _fromLat, _fromLon, _toLat = 18, _toLon = 12;
    private (double Latitude, double Longitude)? _target;
    private string? _country;
    private long _started;
    private float _phase;
    private Point _center;

    public GlobeBackdrop()
    {
        Drawable = this; InputTransparent = true; FlowDirection = FlowDirection.LeftToRight;
        _timer = Dispatcher.CreateTimer(); _timer.Interval = TimeSpan.FromMilliseconds(50);
        _timer.Tick += (_, _) =>
        {
            var t = Math.Clamp((Environment.TickCount64 - _started) / 1900d, 0, 1);
            var eased = t * t * (3 - 2 * t);
            _latitude = _fromLat + (_toLat - _fromLat) * eased;
            _longitude = _fromLon + (_toLon - _fromLon) * eased;
            _phase += .045f; Invalidate(); UpdateTimer();
        };
        Loaded += (_, _) => { _loaded = true; PowerButton.VisibilityChanged += Visibility; UpdateTimer(); };
        Unloaded += (_, _) => { _loaded = false; PowerButton.VisibilityChanged -= Visibility; _timer.Stop(); };
    }
    private static (double, double)[] BuildLand()
    {
        var points = new List<(double, double)>();
        for (var y = 0; y < WorldMap.Rows; y++)
            for (var x = 0; x < WorldMap.Columns; x++)
                if (WorldMap.IsLand(x, y)) points.Add((WorldMap.TopLatitude - y * WorldMap.CellDegrees, -180 + (x + .5) * WorldMap.CellDegrees));
        return points.ToArray();
    }
    private void Visibility(object? sender, EventArgs e) => UpdateTimer();
    public void SetActive(bool active) { _active = active; UpdateTimer(); }
    public void SetCenter(Point center) { _center = center; Invalidate(); }
    public void SetCountry(string? code)
    {
        if (_country == code) return;
        _country = code; _target = WorldMap.CountryPoint(code);
        _fromLat = _latitude; _fromLon = _longitude;
        _toLat = (_target?.Latitude ?? 38) - 20;
        var destination = (_target?.Longitude ?? -18) + 32;
        _toLon = _longitude + (((destination - _longitude) % 360 + 540) % 360 - 180);
        _started = Environment.TickCount64;
        if (Motion.Reduced) { _latitude = _toLat; _longitude = _toLon; }
        Invalidate(); UpdateTimer();
    }
    private void UpdateTimer()
    {
        if (_loaded && _active && PowerButton.AppVisible && !Motion.Reduced &&
            (Environment.TickCount64 - _started < 1900 || Motion.Enhanced)) _timer.Start();
        else _timer.Stop();
    }
    private (float X, float Y, float Depth) Project(double latitude, double longitude)
    {
        var lat = latitude * Math.PI / 180; var lon = (longitude - _longitude) * Math.PI / 180;
        var tilt = _latitude * Math.PI / 180;
        return ((float)(Math.Cos(lat) * Math.Sin(lon)),
            (float)-(Math.Cos(tilt) * Math.Sin(lat) - Math.Sin(tilt) * Math.Cos(lat) * Math.Cos(lon)),
            (float)(Math.Sin(tilt) * Math.Sin(lat) + Math.Cos(tilt) * Math.Cos(lat) * Math.Cos(lon)));
    }
    public void Draw(ICanvas canvas, RectF rect)
    {
        if (_center.Y <= 0) return;
        var cx = (float)_center.X; var cy = (float)_center.Y;
        var radius = rect.Width * .46f; var color = Rtl.Res("Primary2");
        for (var ring = 24; ring > 0; ring--)
        {
            canvas.FillColor = color.WithAlpha(.0028f);
            canvas.FillCircle(cx, cy, radius * (.72f + ring * .025f));
        }
        foreach (var (lat, lon) in Land)
        {
            var p = Project(lat, lon); if (p.Depth <= 0) continue;
            canvas.FillColor = color.WithAlpha(.035f + .16f * p.Depth * p.Depth);
            canvas.FillCircle(cx + p.X * radius, cy + p.Y * radius, .8f + .45f * p.Depth);
        }
        if (_target is not { } target) return;
        var pin = Project(target.Latitude, target.Longitude); if (pin.Depth <= .05f) return;
        var x = cx + pin.X * radius; var y = cy + pin.Y * radius;
        var pulse = Motion.Reduced ? 0 : (MathF.Sin(_phase) + 1) / 2;
        canvas.StrokeColor = color.WithAlpha(.25f); canvas.StrokeSize = 1.5f;
        canvas.DrawCircle(x, y, 7 + 6 * pulse);
        canvas.FillColor = color.WithAlpha(.15f); canvas.FillCircle(x, y, 8);
        canvas.FillColor = color; canvas.FillCircle(x, y, 3.5f);
    }
}
