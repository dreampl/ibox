namespace JackiVpn.Domain.Bar;

public sealed record PhoneNotice(string Id, string App, string Title, string? Text, DateTimeOffset At)
{
    public string? AppName { get; init; }
    public string? IconPng { get; init; }
}
public sealed record PhoneSnapshot(string Id, string Name, int? Battery, bool Charging, IReadOnlyList<PhoneNotice> Notices);

public sealed record PhoneAlert(string Title, string Detail, string App, string Device, string? IconPng = null);
