using Xunit;

namespace JackiVpn.Linux.UiTests;

public sealed class ClaudePolicyTests
{
    [Fact]
    public void Disconnected_policy_blocks_both_address_families_and_children_inherit_it()
    {
        var policy = LinuxClaudeGuard.BuildPolicy("1000", "/home/review", true);
        Assert.Contains("deny network inet,", policy);
        Assert.Contains("deny network inet6,", policy);
        Assert.Contains("/** ix,", policy);
        Assert.Contains("profile ibox-claude-1000", policy);
        var directory = Path.Combine(AppContext.BaseDirectory, "visuals");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "claude-guard-block.profile"), policy);
        var connected = LinuxClaudeGuard.BuildPolicy("1000", "/home/review", false);
        Assert.DoesNotContain("deny network", connected);
        File.WriteAllText(Path.Combine(directory, "claude-guard-connected.profile"), connected);
    }
    [Theory]
    [InlineData("../root", "/home/review")]
    [InlineData("1000", "/home/*")]
    [InlineData("1000", "/home/review\nprofile injected {}")] 
    public void Invalid_profile_identity_is_rejected(string uid, string home) =>
        Assert.Throws<ArgumentException>(() => LinuxClaudeGuard.BuildPolicy(uid, home, true));
}
