using System.Text.RegularExpressions;
using JackiVpn.Domain.Profiles;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.Application.Smart;

public static partial class CountrySelection
{
    public static string? Country(ProxyProfile profile,string? measured=null)
    {
        if(measured is { Length:2 }) {return measured.ToUpperInvariant();}
        var name=profile.DisplayName;var country=CountryGuess.FromName(name);
        if(country=="IR" && ConfigTraits.IsRelay(profile)) {country=CountryGuess.FromName(TransitCountry().Replace(name," "))??country;}
        return country;
    }
    public static List<ProxyProfile> Restrict(IEnumerable<ProxyProfile> profiles,string code,Func<ProxyProfile,string?> measured)=>profiles.Where(p=>string.Equals(Country(p,measured(p)),code,StringComparison.OrdinalIgnoreCase)).ToList();
    public static List<ProxyProfile> RelayFirst(IEnumerable<ProxyProfile> ranked)=>ranked.OrderByDescending(ConfigTraits.IsRelay).ToList();
    [GeneratedRegex(@"🇮🇷|ایران|(?<![A-Za-z])(?:IR|Iran)(?![A-Za-z])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex TransitCountry();
}
