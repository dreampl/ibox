using System.Text;
using JackiVpn.Agent;

namespace JackiVpn.Linux;

internal static class InteractiveShell
{
    private const string Reset = "\u001b[0m";
    private const string Blue = "\u001b[38;5;75m";
    private const string Muted = "\u001b[38;5;245m";
    private const string Logo = """
         ██  ██████    ██████   ██   ██
         ██  ██   ██  ██    ██   ██ ██
         ██  ██████   ██    ██    ███
         ██  ██   ██  ██    ██   ██ ██
         ██  ██████    ██████   ██   ██
        """;

    public static Task<int> RunAsync(string[] options)
    {
        var terminal = !Console.IsInputRedirected && !Console.IsOutputRedirected
            && Environment.GetEnvironmentVariable("TERM") != "dumb";
        var color = terminal && !options.Contains("--no-color")
            && Environment.GetEnvironmentVariable("NO_COLOR") is null;
        var animate = terminal && !options.Contains("--no-animation")
            && Environment.GetEnvironmentVariable("IBOX_NO_ANIMATION") != "1";
        if (options.Any(x => x is not ("--no-color" or "--no-animation")))
        {
            Console.Error.WriteLine("Usage: jackivpn shell [--no-animation] [--no-color]");
            return Task.FromResult(2);
        }

        return RunSessionAsync(Console.In, Console.Out, Console.Error, terminal, color, animate,
            (args, output, error) => AgentCli.RunAsync(args, output, error, ""));
    }

    internal static async Task<int> RunSessionAsync(TextReader input, TextWriter output, TextWriter error,
        bool terminal, bool color, bool animate, Func<string[], TextWriter, TextWriter, Task<int>> execute)
    {
        string Paint(string value, string ink) => color ? ink + value + Reset : value;
        if (terminal)
        {
            await output.WriteLineAsync();
            foreach (var line in Logo.Split('\n'))
            {
                await output.WriteLineAsync(Paint(line.TrimEnd('\r'), Blue));
                if (animate) { await Task.Delay(45); }
            }

            await output.WriteLineAsync(Paint("  IBOX / LINUX  ·  LOCAL CONTROL", Muted));
            await output.WriteLineAsync("  Type help for commands. Exit leaves your VPN running.");
        }

        var lastExit = 0;
        while (true)
        {
            if (terminal)
            {
                await output.WriteAsync(Paint("\n  ibox", Blue) + Paint(" › ", Muted));
                await output.FlushAsync();
            }

            var line = await input.ReadLineAsync();
            if (line is null) { return lastExit; }
            string[] words;
            try { words = Parse(line); }
            catch (FormatException ex)
            {
                await error.WriteLineAsync(ex.Message);
                lastExit = 2;
                continue;
            }

            if (words.Length == 0) { continue; }
            if (words is ["exit"] or ["quit"]) { return lastExit; }
            if (words is ["clear"])
            {
                if (terminal && color) { await output.WriteAsync("\u001b[2J\u001b[H"); }
                continue;
            }

            if (words[0] is "mcp" or "hook")
            {
                await error.WriteLineAsync("Run this outside the interactive shell: jackivpn ctl " + words[0]);
                lastExit = 2;
                continue;
            }

            using var result = new StringWriter();
            using var problem = new StringWriter();
            var pending = execute(words, result, problem);
            var frame = 0;
            var spun = false;
            while (animate && !pending.IsCompleted)
            {
                spun = true;
                await output.WriteAsync("\r  " + Paint("[" + new string(' ', frame % 4) + "·" + new string(' ', 3 - frame % 4) + "]", Blue) + " Working…");
                await output.FlushAsync();
                frame++;
                await Task.WhenAny(pending, Task.Delay(130));
            }

            if (spun) { await output.WriteAsync("\r                            \r"); }
            lastExit = await pending;
            // Pipe responses and errors are untrusted terminal text; only our own decoration uses ANSI.
            await output.WriteAsync(SafeText(result.ToString()));
            await error.WriteAsync(SafeText(problem.ToString()));
            if (terminal && words[0] is "help" or "-h" or "--help")
            {
                await output.WriteLineAsync("  clear · clear terminal     exit · leave shell (keep VPN running)");
            }
        }
    }

    internal static string SafeText(string value) => new(value.Where(c => !char.IsControl(c) || c is '\n' or '\r' or '\t').ToArray());

    internal static string[] Parse(string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        char quote = '\0';
        var started = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\\' && quote != '\'')
            {
                if (++i == line.Length) { throw new FormatException("Trailing escape: finish the command on one line."); }
                word.Append(line[i]);
                started = true;
            }
            else if (quote != '\0')
            {
                if (c == quote) { quote = '\0'; } else { word.Append(c); }
            }
            else if (c is '\'' or '"') { quote = c; started = true; }
            else if (char.IsWhiteSpace(c))
            {
                if (started) { words.Add(word.ToString()); word.Clear(); started = false; }
            }
            else { word.Append(c); started = true; }
        }

        if (quote != '\0') { throw new FormatException("Unclosed quote. Use matching single or double quotes."); }
        if (started) { words.Add(word.ToString()); }
        return words.ToArray();
    }
}
