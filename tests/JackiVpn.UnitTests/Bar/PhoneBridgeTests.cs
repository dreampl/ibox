using System.Text;
using FluentAssertions;
using JackiVpn.Domain.Bar;
using JackiVpn.Application.Account;
using JackiVpn.Domain.Visuals;
using System.Text.Json;

namespace JackiVpn.UnitTests.Bar;

public sealed class PhoneBridgeTests
{
    [Fact]
    public void Sharing_and_body_text_require_separate_opt_ins_and_reset_clears_both()
    {
        var bridge = new PhoneBridge(new Tokens());
        bridge.Add("1","Chat","Title","Secret body"); bridge.Payload().Should().BeNull();
        bridge.Share = true; bridge.Add("2","Chat","Title","Secret body");
        JsonSerializer.Serialize(bridge.Payload()).Should().NotContain("Secret body");
        bridge.IncludeText = true; bridge.Add("3","Chat","Title","Permitted body");
        JsonSerializer.Serialize(bridge.Payload()).Should().Contain("Permitted body");
        bridge.Reset(); bridge.Share.Should().BeFalse(); bridge.Receive.Should().BeFalse(); bridge.IncludeText.Should().BeFalse(); bridge.Payload().Should().BeNull();
    }
    [Fact]
    public void All_setup_symbols_have_matching_finite_contours_for_native_morphing()
    {
        foreach(var symbol in Enum.GetValues<SetupSymbol>())
        {
            var points=SetupSymbols.Points(symbol); points.Should().HaveCount(SetupSymbols.Samples);
            points.Should().OnlyContain(p => double.IsFinite(p.X) && double.IsFinite(p.Y) && p.X >= 0 && p.Y >= 0 && p.X <= 24 && p.Y <= 24);
        }
    }
    private sealed class Tokens : ISecureTokenStore
    {
        private readonly Dictionary<string,string> _tokens=[];
        public string? Get(string key)=>_tokens.GetValueOrDefault(key);
        public void Set(string key,string value)=>_tokens[key]=value;
        public void Remove(string key)=>_tokens.Remove(key);
    }
    [Fact]
    public void Fragmented_ancs_data_is_not_emitted_until_all_requested_attributes_arrive()
    {
        var data = new List<byte> { 0, 7,0,0,0 };
        foreach (var (id, value) in new[] { ((byte)0,"com.apple.MobileSMS"), ((byte)1,"سلام"), ((byte)3,"پیام تازه") })
        {
            var text = Encoding.UTF8.GetBytes(value); data.Add(id); data.Add((byte)text.Length); data.Add(0); data.AddRange(text);
        }
        for (var i=0; i<data.Count; i++) { AncsProtocol.TryRead(data.ToArray().AsSpan(0,i), 7, out _).Should().BeFalse(); }
        AncsProtocol.TryRead(data.ToArray(), 7, out var notice).Should().BeTrue(); notice!.Title.Should().Be("سلام");
        AncsProtocol.TryRead(data.ToArray(), 8, out _).Should().BeFalse();
        AncsProtocol.Request(7).Take(5).Should().Equal(0,7,0,0,0);
    }
    [Fact]
    public void Phone_inbox_deduplicates_summaries_and_only_warns_once_until_recharged()
    {
        var inbox = new PhoneInbox();
        var phone = new PhoneSnapshot("p", "Phone", 19, false, [new("n","Chat","Title",null,DateTimeOffset.UtcNow)]);
        inbox.Update([phone]).Should().HaveCount(2);
        inbox.Update([phone]).Should().BeEmpty();
        inbox.Update([phone with { Battery = 80 }]).Should().BeEmpty();
        inbox.Update([phone with { Battery = 10 }]).Should().ContainSingle();
        inbox.Update([phone with { Notices = [new("old","Chat","Expired",null,DateTimeOffset.UtcNow.AddMinutes(-5))] }]).Should().BeEmpty();
    }
}
