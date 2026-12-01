using System.Text.Json;
using System.Text.Json.Serialization;

namespace JackiVpn.Domain.Agent;

/// <summary>
/// The local control channel of a running IBOX (for the command line and AI agents through MCP). One JSON object per
/// line each way over a pipe only the same OS user can open. Off unless the user turns it on; changing anything
/// (connect, rules, DNS) needs a second switch. Server credentials are never part of any answer.
/// </summary>
public static class AgentProtocol
{
    public const int Version = 1;

    /// <summary>Pipe name: per user, so two accounts on one machine never meet.</summary>
    public static string PipeName(string user) => "ibox-agent-" + new string(user.Where(char.IsAsciiLetterOrDigit).Take(32).ToArray()).ToLowerInvariant();

    public const int MaxLineBytes = 64 * 1024;

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

        // Answers go to terminals and JSON-RPC, never into HTML: keep quotes and non-ASCII names readable.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}

public static class AgentMethods
{
    public const string Status = "status";
    public const string ListServers = "servers.list";
    public const string Connect = "connect";
    public const string Disconnect = "disconnect";
    public const string SetMode = "mode.set";
    public const string ListRules = "rules.list";
    public const string AddRule = "rules.add";
    public const string RemoveRule = "rules.remove";
    public const string GetDns = "dns.get";
    public const string SetDns = "dns.set";
    public const string ListSubscriptions = "subscriptions.list";
    public const string AddSubscription = "subscriptions.add";
    public const string RefreshSubscription = "subscriptions.refresh";
    public const string RemoveSubscription = "subscriptions.remove";
    public const string ImportProfiles = "profiles.import";
    public const string SpeedTest = "speedtest.run";

    /// <summary>Ecosystem (IBAR): status with usage, traffic mode, Dual VPN and network in one answer.</summary>
    public const string EcoStatus = "eco.status";
    public const string SetTraffic = "traffic.set";
    public const string SetDualVpn = "dualvpn.set";

    /// <summary>Keeps the connection open and sends eco.status again whenever it changes (at most once a second).</summary>
    public const string Watch = "status.watch";

    /// <summary>IBAR shows the notch: IBOX hides its own while this connection is open.</summary>
    public const string NotchYield = "notch.yield";

    /// <summary>The owner's news: mark these ids read (params: ids; IBAR's "mark as read").</summary>
    public const string NewsRead = "news.read";

    /// <summary>Methods that change something (need "allow changes").</summary>
    public static readonly IReadOnlySet<string> Changing = new HashSet<string>(StringComparer.Ordinal) { AddSubscription, RefreshSubscription, RemoveSubscription, ImportProfiles, Connect, Disconnect, SetMode, AddRule, RemoveRule, SetDns, SetTraffic, SetDualVpn, NewsRead };

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { ListSubscriptions, AddSubscription, RefreshSubscription, RemoveSubscription, ImportProfiles, Status, ListServers, Connect, Disconnect, SetMode, ListRules, AddRule, RemoveRule, GetDns, SetDns, SpeedTest, EcoStatus, SetTraffic, SetDualVpn, Watch, NotchYield, NewsRead };
}

public sealed record AgentRequest(int Id, string Method, JsonElement? Params = null);

public sealed record AgentResponse(int Id, bool Ok, JsonElement? Result = null, string? Error = null);

public sealed record AgentStatus
{
    public required string State { get; init; }
    public string? Server { get; init; }
    public string? Mode { get; init; }
    public string? Country { get; init; }
    public string? City { get; init; }
    public string? PublicIp { get; init; }
    public double? LatencyMs { get; init; }
    public long? DownloadBytesPerSecond { get; init; }
    public long? UploadBytesPerSecond { get; init; }
    public DateTimeOffset? ConnectedSinceUtc { get; init; }
    public string? LastError { get; init; }
    public bool SmartConnect { get; init; }
}

public sealed record AgentServer(string Id, string Name, string Protocol, string? Country, double? LatencyMs, string Health, bool Selected, bool Active);

public sealed record AgentRule(string Id, string Name, string Action, bool Enabled, string Summary);

/// <summary>rules.add: a rule from plain lists (domain suffixes, IPs/CIDRs, app executables); action direct, proxy or block.</summary>
public sealed record AgentRuleRequest(string Name, string Action, IReadOnlyList<string>? Domains = null, IReadOnlyList<string>? Ips = null, IReadOnlyList<string>? Apps = null);

public sealed record AgentConnectRequest(string? Server = null, bool? Smart = null);

public sealed record AgentDnsRequest(string Selection, string? Address = null, bool Doh = false, string? Host = null);

public sealed record AgentDns(string Selection, string InUse, bool UseForDirect);

/// <summary>Everything IBAR shows about IBOX, in one answer (no credentials, no addresses of servers).</summary>
public sealed record AgentEco
{
    public required AgentStatus Status { get; init; }

    /// <summary>normal, eco, gaming, streaming, work (the chosen one; "auto" when IBOX decides).</summary>
    public string TrafficMode { get; init; } = "normal";

    public long UsedTodayBytes { get; init; }

    public string? DualVpnName { get; init; }

    public bool DualVpnOn { get; init; }

    public string? DualVpnText { get; init; }

    /// <summary>The network IBOX recognised (Wi-Fi name, company domain…).</summary>
    public string? Network { get; init; }

    /// <summary>Unread news from the provider's owner, newest first (never the subscription it came through).</summary>
    public IReadOnlyList<AgentNews>? News { get; init; }
    public IReadOnlyList<Bar.PhoneSnapshot>? Phones { get; init; }
}

/// <summary>One unread message from the provider: <see cref="Id"/> is unique across subscriptions.</summary>
public sealed record AgentNews(string Id, string? Title, string Text, DateTimeOffset AtUtc, string Level = "info");
