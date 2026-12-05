namespace JackiVpn.Domain.Visuals;

public enum ConnectionGlobeState { Idle, Connecting, Connected }

public readonly record struct ConnectionGlobeFrame(double Latitude, double Longitude, double Zoom, double Glow, double Progress);

public sealed class ConnectionGlobeMotion
{
    private ConnectionGlobeFrame _from = new(18, 12, 1, .2, 1);
    private long _started;
    private string? _country;
    public ConnectionGlobeState State { get; private set; }
    public (double Latitude, double Longitude)? Target { get; private set; }
    public const int ArrivalMilliseconds = 3400;

    public void SetState(ConnectionGlobeState state, string? country, long now)
    {
        country = state == ConnectionGlobeState.Connected ? country?.ToUpperInvariant() : null;
        if (State == state && _country == country) return;
        _from = Sample(now); _started = now; State = state; _country = country;
        Target = WorldMap.CountryPoint(country);
    }

    public ConnectionGlobeFrame Sample(long now, bool reduced = false)
    {
        var seconds = Math.Max(0, now - _started) / 1000d;
        if(State==ConnectionGlobeState.Connecting) seconds=Math.Min(seconds,4);
        var t = reduced ? 1 : Math.Clamp(seconds / (State == ConnectionGlobeState.Connected ? 3.4 : 2.2), 0, 1);
        var ease = t * t * t * (t * (t * 6 - 15) + 10);
        if (State == ConnectionGlobeState.Connecting && !reduced)
        {
            var launch = 1 - Math.Exp(-seconds * 1.7);
            // Accelerate from rest so the globe does not jump when connection work starts.
            var travel = 24 * (seconds - (1 - Math.Exp(-seconds * 1.4)) / 1.4);
            return new(_from.Latitude + Math.Sin(seconds * .55) * 9 * launch, _from.Longitude - travel,
                _from.Zoom + (1.1 - _from.Zoom) * launch, _from.Glow + (1 - _from.Glow) * launch, launch);
        }
        var latitude = (Target?.Latitude ?? 38) - 20;
        var longitude = (Target?.Longitude ?? -20) + 32;
        var delta = ((longitude - _from.Longitude) % 360 + 540) % 360 - 180;
        var zoom = State == ConnectionGlobeState.Connected ? 1.04 : 1;
        var glow = State == ConnectionGlobeState.Connected ? .78 : .2;
        return new(_from.Latitude + (latitude - _from.Latitude) * ease, _from.Longitude + delta * ease,
            _from.Zoom + (zoom - _from.Zoom) * ease, _from.Glow + (glow - _from.Glow) * ease, ease);
    }

    public bool NeedsFrames(long now)=>now-_started<(State==ConnectionGlobeState.Connecting?4000:State==ConnectionGlobeState.Connected?ArrivalMilliseconds+2100:2200);

    public bool IsTransitioning(long now) => now - _started < (State == ConnectionGlobeState.Connected ? ArrivalMilliseconds : 2200);
}
