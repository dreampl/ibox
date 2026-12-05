namespace JackiVpn.Application.Account;

public static class LoginReturn
{
    public const string Scheme="ibox";
    public const string Host="signin-complete";
    public const string Callback="ibox://signin-complete";
    public static bool IsCallback(string? value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri) && uri.Scheme==Scheme && uri.Host==Host;
}
