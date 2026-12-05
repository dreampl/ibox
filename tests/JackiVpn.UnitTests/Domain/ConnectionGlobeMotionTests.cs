using FluentAssertions;
using JackiVpn.Domain.Visuals;
using Xunit;

namespace JackiVpn.UnitTests.Domain;

public sealed class ConnectionGlobeMotionTests
{
    [Fact]
    public void Connection_success_preserves_the_current_camera_before_arrival()
    {
        var motion = new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connecting, null, 1000);
        var before = motion.Sample(2800);
        motion.SetState(ConnectionGlobeState.Connected, "NL", 2800);
        var after = motion.Sample(2800);
        after.Latitude.Should().Be(before.Latitude);
        after.Longitude.Should().Be(before.Longitude);
        after.Zoom.Should().Be(before.Zoom);
        after.Glow.Should().Be(before.Glow);
        motion.Sample(6200).Progress.Should().Be(1);
    }

    [Fact]
    public void Repeated_busy_notifications_do_not_restart_the_cinematic()
    {
        var motion = new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connecting, null, 1000);
        var before = motion.Sample(3000);
        motion.SetState(ConnectionGlobeState.Connecting, null, 3000);
        motion.Sample(3000).Should().Be(before);
        motion.Sample(3100).Longitude.Should().BeLessThan(before.Longitude);
    }

    [Fact]
    public void Arrival_takes_the_short_route_even_after_a_long_connection_attempt()
    {
        var motion = new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connecting, null, 1000);
        var before = motion.Sample(100000);
        motion.SetState(ConnectionGlobeState.Connected, "JP", 100000);
        var arrival = motion.Sample(104000);
        Math.Abs(arrival.Longitude - before.Longitude).Should().BeLessThanOrEqualTo(180);
        arrival.Latitude.Should().BeApproximately(WorldMap.CountryPoint("JP")!.Value.Latitude - 20, .0001);
    }

    [Fact]
    public void Reduced_motion_shows_a_static_destination_without_travel()
    {
        var motion = new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connected, "US", 1000);
        motion.Sample(1000, true).Should().Be(motion.Sample(9000, true));
        motion.Sample(1000, true).Progress.Should().Be(1);
    }

    [Fact]
    public void Disconnect_clears_the_location_marker_and_returns_from_the_current_camera()
    {
        var motion = new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connected, "NL", 1000);
        var before = motion.Sample(5000);
        motion.SetState(ConnectionGlobeState.Idle, null, 5000);
        motion.Target.Should().BeNull();
        motion.Sample(5000).Longitude.Should().Be(before.Longitude);
        motion.IsTransitioning(8000).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ZZ")]
    public void Missing_country_does_not_invent_a_location(string? country)
    {
        var motion = new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connected, country, 1000);
        motion.Target.Should().BeNull();
    }
    [Fact]
    public void Long_waits_stop_camera_work_but_a_late_success_still_arrives_smoothly()
    {
        var motion=new ConnectionGlobeMotion();
        motion.SetState(ConnectionGlobeState.Connecting,null,1000);
        motion.NeedsFrames(6000).Should().BeFalse();
        motion.Sample(6000).Should().Be(motion.Sample(60000));
        var stopped=motion.Sample(60000);
        motion.SetState(ConnectionGlobeState.Connected,"NL",60000);
        motion.Sample(60000).Longitude.Should().Be(stopped.Longitude);
        motion.NeedsFrames(60000).Should().BeTrue();
        motion.NeedsFrames(67000).Should().BeFalse();
    }

}
