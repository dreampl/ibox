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
    private global::Android.Graphics.Bitmap? _landBitmap;
    private global::Android.Graphics.Canvas? _landCanvas;
    private Microsoft.Maui.Graphics.IImage? _landImage;
    private readonly float[][] _buckets=Enumerable.Range(0,8).Select(_=>new float[Land.Length*2]).ToArray();
    private readonly int[] _counts=new int[8];
    private readonly global::Android.Graphics.Paint _dotPaint=new(global::Android.Graphics.PaintFlags.AntiAlias) {StrokeCap=global::Android.Graphics.Paint.Cap.Round};
    private (double Latitude,double Longitude,Color Color)? _cachedCamera;
    private (PowerVisual Visual,string? Country)? _state;
    private const int TextureSize=640;

    public GlobeBackdrop()
    {
        Drawable = this; InputTransparent = true; FlowDirection = FlowDirection.LeftToRight;
        _timer = Dispatcher.CreateTimer();
        _timer.Tick += (_, _) => { if(Motion.Reduced) {UpdateTimer();} Invalidate(); };
        Loaded += (_, _) => { _loaded = true; if(Handler?.PlatformView is global::Android.Views.View native) native.SetLayerType(global::Android.Views.LayerType.Hardware,null); PowerButton.VisibilityChanged += Visibility; UpdateTimer(); };
        Unloaded += (_, _) => { _loaded = false; PowerButton.VisibilityChanged -= Visibility; _timer.Stop(); ReleaseTexture(); };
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
    public void SetCenter(Point center) { if(_center==center)return; _center = center; Invalidate(); }
    public void SetState(PowerVisual visual, string? country)
    {
        if(_state==(visual,country)) return;
        _state=(visual,country);
        var state = visual switch { PowerVisual.Busy => ConnectionGlobeState.Connecting, PowerVisual.Connected => ConnectionGlobeState.Connected, _ => ConnectionGlobeState.Idle };
        _motion.SetState(state, country, Environment.TickCount64);
        Invalidate(); UpdateTimer();
    }
    private void UpdateTimer()
    {
        var interval=TimeSpan.FromMilliseconds(Motion.Enhanced ? 33 : 66);
        if(_timer.Interval!=interval) _timer.Interval=interval;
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
        DrawGlow(canvas,cx,cy,radius*1.3f,color.WithAlpha(.035f+glow*(.075f+pulse*.04f)));
        var lat = frame.Latitude * Math.PI / 180; var lon = frame.Longitude * Math.PI / 180;
        var sinLat = (float)Math.Sin(lat); var cosLat = (float)Math.Cos(lat);
        var sinLon = (float)Math.Sin(lon); var cosLon = (float)Math.Cos(lon);
        GlobePoint Project(GlobePoint p)
        {
            var z = p.X * sinLon + p.Z * cosLon;
            return new(p.X * cosLon - p.Z * sinLon, sinLat * z - cosLat * p.Y, sinLat * p.Y + cosLat * z);
        }
        var camera=(frame.Latitude,frame.Longitude,color);
        if(_cachedCamera!=camera || _landImage is null)
        {
            EnsureTexture(); Array.Clear(_counts);
            foreach(var point in Land)
            {
                var p=Project(point); if(p.Z<=0) continue;
                var bucket=Math.Min(7,(int)(p.Z*8)); var i=_counts[bucket];
                _buckets[bucket][i]=TextureSize*(.5f+p.X*.49f);
                _buckets[bucket][i+1]=TextureSize*(.5f+p.Y*.49f);
                _counts[bucket]+=2;
            }
            _landBitmap!.EraseColor(global::Android.Graphics.Color.Transparent);
            for(var bucket=0;bucket<8;bucket++)
            {
                var depth=(bucket+.5f)/8;
                _dotPaint.Color=new global::Android.Graphics.Color((byte)(color.Red*255),(byte)(color.Green*255),(byte)(color.Blue*255),(byte)((.025f+.21f*depth*depth)*255));
                _dotPaint.StrokeWidth=1.8f+depth*.65f;
                _landCanvas!.DrawPoints(_buckets[bucket],0,_counts[bucket],_dotPaint);
            }
            _cachedCamera=camera;
        }
        canvas.DrawImage(_landImage!,cx-radius/.98f,cy-radius/.98f,radius*2/.98f,radius*2/.98f);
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
        DrawGlow(canvas,x,y,30+12*pulse,color.WithAlpha(visibility*(.2f+pulse*.15f)));
        canvas.StrokeColor = color.WithAlpha(visibility * (.18f + pulse * .15f)); canvas.StrokeSize = 1.5f;
        canvas.DrawCircle(x, y, 8 + 7 * pulse);
        canvas.FillColor = color.WithAlpha(visibility); canvas.FillCircle(x, y, 3.5f);
    }
    private void EnsureTexture()
    {
        if(_landBitmap is not null) return;
        _landBitmap=global::Android.Graphics.Bitmap.CreateBitmap(TextureSize,TextureSize,global::Android.Graphics.Bitmap.Config.Argb8888!)!;
        _landCanvas=new global::Android.Graphics.Canvas(_landBitmap);
        _landImage=new Microsoft.Maui.Graphics.Platform.PlatformImage(_landBitmap);
    }
    private void ReleaseTexture()
    {
        _landCanvas?.Dispose(); _landCanvas=null;
        _landImage?.Dispose(); _landImage=null;
        _landBitmap=null; _cachedCamera=null;
    }
    internal static void DrawGlow(ICanvas canvas,float x,float y,float radius,Color color)
    {
        canvas.SaveState();
        var bounds=new RectF(x-radius,y-radius,radius*2,radius*2);
        var paint=new RadialGradientPaint(new[] {new PaintGradientStop(0,color),new PaintGradientStop(1,color.WithAlpha(0))}) {Center=new Point(.5,.5),Radius=.5};
        canvas.SetFillPaint(paint,bounds);canvas.FillCircle(x,y,radius);canvas.RestoreState();
    }

}
