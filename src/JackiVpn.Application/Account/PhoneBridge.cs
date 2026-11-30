using System.Text.Json.Nodes;
using JackiVpn.Domain.Bar;

namespace JackiVpn.Application.Account;

public sealed class PhoneBridge(ISecureTokenStore tokens)
{
    private readonly object _gate = new();
    private readonly Queue<PhoneNotice> _outgoing = new();
    public bool Share { get => tokens.Get("phone-share") == "yes"; set { tokens.Set("phone-share", value ? "yes" : "no"); if (!value) { lock (_gate) { _outgoing.Clear(); } } } }
    public bool Receive { get => tokens.Get("phone-receive") == "yes"; set { tokens.Set("phone-receive", value ? "yes" : "no"); if (!value) { Current = []; } Changed?.Invoke(this, EventArgs.Empty); } }
    public bool IncludeText { get => tokens.Get("phone-text") == "yes"; set => tokens.Set("phone-text", value ? "yes" : "no"); }
    public Func<(int? Level, bool Charging)>? SampleBattery { get; set; }
    public int? Battery { get; set; }
    public bool Charging { get; set; }
    public IReadOnlyList<PhoneSnapshot> Current { get; private set; } = [];
    public event EventHandler? Changed;
    public void Add(string id, string app, string title, string? text, string? appName = null, string? iconPng = null)
    {
        if (!Share) { return; }
        static string Clean(string text, int max) => new(text.Where(c => !char.IsControl(c)).Take(max).ToArray());
        lock (_gate)
        {
            _outgoing.Enqueue(new(Clean(id, 100), Clean(app, 80), Clean(title, 160), IncludeText && text is not null ? Clean(text, 240) : null, DateTimeOffset.UtcNow) { AppName = appName is null ? null : Clean(appName,80), IconPng = iconPng is { Length: <= 16384 } ? iconPng : null });
            while (_outgoing.Count > 20) { _outgoing.Dequeue(); }
        }
    }
    public object? Payload()
    {
        if (!Share) { return null; }
        if (SampleBattery is { } sample)
        {
            try { var state = sample(); Battery = state.Level; Charging = state.Charging; }
            catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException) { Battery = null; }
        }
        lock (_gate)
        {
            while (_outgoing.Count > 0 && DateTimeOffset.UtcNow - _outgoing.Peek().At > TimeSpan.FromSeconds(120)) { _outgoing.Dequeue(); }
            return new { battery = Battery, charging = Charging, notices = _outgoing.Select(n => new { id = n.Id, app = n.App, title = n.Title, text = IncludeText ? n.Text : null, at = n.At, app_name = n.AppName, icon_png = n.IconPng }).ToArray() };
        }
    }
    public void Read(JsonNode? node)
    {
        if (!Receive || node is not JsonArray phones) { if (Current.Count != 0) { Current = []; Changed?.Invoke(this, EventArgs.Empty); } return; }
        Current = phones.OfType<JsonObject>().Take(16).Select(p => new PhoneSnapshot(p["id"]?.ToString() ?? "", p["name"]?.ToString() ?? "Phone", p["battery"] is JsonValue b && b.TryGetValue<int>(out var level) && level is >= 0 and <= 100 ? level : null, p["charging"]?.ToString() == "true",
            (p["notices"] as JsonArray ?? []).OfType<JsonObject>().Take(20).Where(n => DateTimeOffset.TryParse(n["at"]?.ToString(), out var at) && DateTimeOffset.UtcNow - at < TimeSpan.FromSeconds(120)).Select(n => new PhoneNotice(n["id"]?.ToString() ?? "", n["app"]?.ToString() ?? "", n["title"]?.ToString() ?? "", n["text"]?.ToString(), DateTimeOffset.Parse(n["at"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture)) { AppName = n["app_name"]?.ToString(), IconPng = n["icon_png"]?.ToString() is { Length: <= 16384 } icon ? icon : null }).ToArray())).ToArray();
        Changed?.Invoke(this, EventArgs.Empty);
    }
    public void Reset() { Share = false; Receive = false; tokens.Remove("phone-text"); }
}
