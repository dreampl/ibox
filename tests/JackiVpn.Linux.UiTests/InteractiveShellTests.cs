using Xunit;

namespace JackiVpn.Linux.UiTests;

public sealed class InteractiveShellTests
{
    [Fact]
    public void Quoted_names_and_config_punctuation_are_preserved_without_shell_expansion()
    {
        Assert.Equal(new[] { "connect", "Netherlands premium" }, InteractiveShell.Parse("connect 'Netherlands premium'"));
        Assert.Equal(new[] { "import", "vless://id@host:443?security=tls&path=/x#NL" }, InteractiveShell.Parse("import \"vless://id@host:443?security=tls&path=/x#NL\""));
        Assert.Equal(new[] { "connect", "$(touch /tmp/unwanted); *" }, InteractiveShell.Parse("connect '$(touch /tmp/unwanted); *'"));
        Assert.Throws<FormatException>(() => InteractiveShell.Parse("connect 'unfinished"));
    }

    [Fact]
    public async Task Redirected_session_has_no_banner_ansi_or_prompts_and_returns_last_exit_code()
    {
        using var input = new StringReader("status --json\nexit\n");
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await InteractiveShell.RunSessionAsync(input, output, error, false, false, false, (args, o, _) =>
        {
            Assert.Equal(new[] { "status", "--json" }, args);
            o.WriteLine("{\"state\":\"Disconnected\"}");
            return Task.FromResult(3);
        });
        Assert.Equal(3, exit);
        Assert.Equal("{\"state\":\"Disconnected\"}" + Environment.NewLine, output.ToString());
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task Malformed_input_and_stdin_consumers_do_not_stop_the_next_command()
    {
        using var input = new StringReader("connect 'oops\nmcp\nstatus\nquit\n");
        using var output = new StringWriter();
        using var error = new StringWriter();
        var calls = 0;
        var exit = await InteractiveShell.RunSessionAsync(input, output, error, true, false, false, (_, o, _) =>
        {
            calls++;
            o.WriteLine("Disconnected");
            return Task.FromResult(0);
        });
        Assert.Equal(1, calls);
        Assert.Equal(0, exit);
        Assert.Contains("Unclosed quote", error.ToString());
        Assert.Contains("outside", error.ToString());
        Assert.DoesNotContain('\u001b', output.ToString());
        Assert.DoesNotContain('\u001b', InteractiveShell.SafeText("server\u001b[31m\u0007"));
    }
}
