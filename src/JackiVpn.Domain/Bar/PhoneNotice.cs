namespace JackiVpn.Domain.Bar;

public sealed record PhoneNotice(string Id, string App, string Title, string? Text, DateTimeOffset At);
public sealed record PhoneSnapshot(string Id, string Name, int? Battery, bool Charging, IReadOnlyList<PhoneNotice> Notices);
