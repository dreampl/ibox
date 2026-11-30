namespace JackiVpn.Domain.Bar;

public sealed class PhoneInbox
{
    private readonly Dictionary<string, DateTimeOffset> _seen = [];
    private readonly HashSet<string> _low = [];
    public IReadOnlyList<PhoneAlert> Update(IReadOnlyList<PhoneSnapshot> phones)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var key in _seen.Where(p => now - p.Value > TimeSpan.FromMinutes(3)).Select(p => p.Key).ToArray()) { _seen.Remove(key); }
        var alerts = new List<PhoneAlert>();
        foreach (var phone in phones.Take(16))
        {
            if (phone.Battery is > 30 || phone.Charging) { _low.Remove(phone.Id); }
            if (phone.Battery is <= 20 && !phone.Charging && _low.Add(phone.Id)) { alerts.Add(new("Battery low", $"{phone.Battery}% remaining", "Phone", phone.Name)); }
            foreach (var notice in phone.Notices.Take(20))
            {
                var key = phone.Id + ":" + notice.Id;
                if (now - notice.At > TimeSpan.FromSeconds(120) || notice.At > now.AddSeconds(30) || !_seen.TryAdd(key, now)) { continue; }
                alerts.Add(new(notice.Title, (string.IsNullOrWhiteSpace(notice.Text) ? "" : notice.Text + "\n") + "From " + phone.Name, notice.AppName ?? notice.App, phone.Name, notice.IconPng));
            }
        }
        return alerts.TakeLast(8).ToArray();
    }
}
