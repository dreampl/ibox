using FluentAssertions;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.UnitTests.Domain;

public sealed class MusicPageRetentionTests
{
    private static readonly DateTimeOffset Start=new(2026,12,3,12,0,0,TimeSpan.Zero);
    [Fact]
    public void Playing_music_survives_leaving_the_page_for_more_than_a_minute()
    {
        var state=new MusicPageRetention();state.Show();state.Playback(true,Start);state.Hide(Start);
        state.ShouldRelease(Start.AddHours(1)).Should().BeFalse();
    }
    [Fact]
    public void Hidden_paused_music_expires_only_after_a_full_minute()
    {
        var state=new MusicPageRetention();state.Show();state.Playback(false,Start);state.Hide(Start);
        state.ShouldRelease(Start.AddSeconds(59)).Should().BeFalse();state.ShouldRelease(Start.AddMinutes(1)).Should().BeTrue();
    }
    [Fact]
    public void Countdown_starts_when_playback_stops_while_hidden()
    {
        var state=new MusicPageRetention();state.Show();state.Playback(true,Start);state.Hide(Start);
        state.Playback(false,Start.AddMinutes(3));state.ShouldRelease(Start.AddMinutes(3).AddSeconds(59)).Should().BeFalse();
        state.ShouldRelease(Start.AddMinutes(4)).Should().BeTrue();
    }
    [Fact]
    public void Reopening_or_resuming_music_cancels_the_idle_countdown()
    {
        var state=new MusicPageRetention();state.Playback(false,Start);state.Hide(Start);state.Show();
        state.ShouldRelease(Start.AddMinutes(2)).Should().BeFalse();state.Hide(Start.AddMinutes(2));state.Playback(true,Start.AddMinutes(2).AddSeconds(30));
        state.ShouldRelease(Start.AddMinutes(4)).Should().BeFalse();
    }
    [Fact]
    public void Unavailable_playback_information_never_evicts_a_possibly_playing_page()
    {
        var state=new MusicPageRetention();state.Hide(Start);state.Playback(null,Start);
        state.ShouldRelease(Start.AddHours(2)).Should().BeFalse();
    }
    [Fact]
    public void Repeated_paused_reports_do_not_postpone_expiry()
    {
        var state=new MusicPageRetention();state.Hide(Start);state.Playback(false,Start);
        state.Playback(false,Start.AddSeconds(58));state.ShouldRelease(Start.AddSeconds(60)).Should().BeTrue();
    }
}
