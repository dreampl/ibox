namespace JackiVpn.Domain.Bar;

public sealed class PhoneInbox
{
    private readonly Dictionary<string, DateTimeOffset> _seen = [];
    private readonly HashSet<string> _low = [];
    public IReadOnlyList<(string Title, string Detail)> Update(IReadOnlyList<PhoneSnapshot> phones)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var key in _seen.Where(p => now - p.Value > TimeSpan.FromMinutes(3)).Select(p => p.Key).ToArray()) { _seen.Remove(key); }
        var alerts = new List<(string, string)>();
        foreach (var phone in phones.Take(16))
        {
            if (phone.Battery is > 30 || phone.Charging) { _low.Remove(phone.Id); }
            if (phone.Battery is <= 20 && !phone.Charging && _low.Add(phone.Id)) { alerts.Add(($"{phone.Name} · Battery low", $"{phone.Battery}% remaining")); }
            foreach (var notice in phone.Notices.Take(20))
            {
                var key = phone.Id + ":" + notice.Id;
                if (now - notice.At > TimeSpan.FromSeconds(120) || notice.At > now.AddSeconds(30) || !_seen.TryAdd(key, now)) { continue; }
                alerts.Add((notice.App + " · " + notice.Title, phone.Name + (string.IsNullOrWhiteSpace(notice.Text) ? "" : " · " + notice.Text)));
            }
        }
        return alerts.TakeLast(8).ToArray();
    }
}
