using FluentAssertions;
using JackiVpn.Application.Smart;
using JackiVpn.Domain.Profiles;

namespace JackiVpn.UnitTests.Application;

public sealed class CountrySelectionTests
{
    private static ProxyProfile P(string name)=>new(){Id=name,Name=name,Protocol=ProxyProtocol.Vless,Server="fixture.invalid",Port=443};
    [Fact]
    public void Country_pool_never_includes_other_countries_or_unknown_nodes()
    {
        var nl=P("NL direct");var de=P("DE relay");var unknown=P("No location");
        CountrySelection.Restrict([nl,de,unknown],"NL",_=>null).Should().Equal(nl);
        CountrySelection.Restrict([de,unknown],"NL",_=>null).Should().BeEmpty();
    }
    [Theory]
    [InlineData("🇮🇷 Relay · 🇳🇱 Netherlands","NL")]
    [InlineData("IR Relay NL","NL")]
    public void Relay_transit_country_does_not_replace_the_exit_country(string name,string expected)=>CountrySelection.Country(P(name)).Should().Be(expected);
    [Fact]
    public void Measured_exit_wins_over_the_name()=>CountrySelection.Country(P("NL relay"),"DE").Should().Be("DE");
    [Fact]
    public void Relays_are_first_while_order_within_each_tier_is_preserved()
    {
        var direct=P("NL direct");var relay=P("NL Relay VIP");var otherRelay=P("NL Relay 2");var otherDirect=P("NL direct 2");
        CountrySelection.RelayFirst([direct,relay,otherRelay,otherDirect]).Should().Equal(relay,otherRelay,direct,otherDirect);
    }
}
