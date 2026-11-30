using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using JackiVpn.Agent;
using JackiVpn.Domain.Agent;

namespace JackiVpn.UnitTests.Agent;

public sealed class NotchQuestionTests
{
    private const string Input = """
        {"hook_event_name":"PreToolUse","tool_name":"AskUserQuestion","tool_input":{"questions":[{"question":"کدام مسیر؟","header":"مسیر","options":[{"label":"هوشمند","description":"انتخاب خودکار"}],"multiSelect":false}]}}
        """;
    [Fact]
    public async Task A_question_round_trips_over_a_real_pipe_with_unicode_and_original_input()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var ct = timeout.Token;
        var name = "ibox-question-test-" + Guid.NewGuid().ToString("N");
        await using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var answer = "answer:" + JsonSerializer.Serialize(new Dictionary<string,string> { ["کدام مسیر؟"] = "هوشمند" });
        var ready = new TaskCompletionSource();
        var serving = Task.Run(async () =>
        {
            var connecting = server.WaitForConnectionAsync(ct); ready.SetResult();
            await connecting;
            return await NotchPipeSession.ServeAsync(server, _ => Task.CompletedTask, (_, _) => Task.FromResult(answer), ct);
        }, ct);
        await ready.Task.WaitAsync(ct);
        var output = new StringWriter();
        await NotchHook.RunAsync("claude", new StringReader(Input), output, name, ct);
        (await serving.WaitAsync(ct)).Should().Be(answer);
        var returned = JsonNode.Parse(output.ToString())!["hookSpecificOutput"]!;
        returned["hookEventName"]!.ToString().Should().Be("PreToolUse");
        returned["permissionDecision"]!.ToString().Should().Be("allow");
        returned["updatedInput"]!["answers"]!["کدام مسیر؟"]!.ToString().Should().Be("هوشمند");
        JsonNode.DeepEquals(returned["updatedInput"]!["questions"], JsonNode.Parse(Input)!["tool_input"]!["questions"]).Should().BeTrue();
    }
    [Fact]
    public void Incomplete_or_wrong_request_answers_fall_back_to_the_assistant()
    {
        var message = NotchBridge.Parse("claude", Input)!;
        NotchBridge.HookOutput(message, "allow").Should().BeNull();
        NotchBridge.HookOutput(message, "answer:{}").Should().BeNull();
        NotchBridge.HookOutput(message, "answer:{\"other\":\"yes\"}").Should().BeNull();
        NotchBridge.Parse("codex", Input).Should().BeNull("Codex hooks cannot supply general-question answers");
    }
    [Fact]
    public void Question_hook_is_scoped_to_its_tool_and_removed_without_touching_user_hooks()
    {
        var installed = AgentHookConfig.ClaudeInstall("""{"hooks":{"PreToolUse":[{"matcher":"Bash","hooks":[{"type":"command","command":"check.sh"}]}]}}""", @"C:\IBOX\ibox-ctl.exe");
        var groups = JsonNode.Parse(installed)!["hooks"]!["PreToolUse"]!.AsArray();
        groups.Should().HaveCount(2);
        groups[1]!["matcher"]!.ToString().Should().Be("AskUserQuestion");
        JsonNode.Parse(AgentHookConfig.ClaudeRemove(installed)!)!["hooks"]!["PreToolUse"]!.AsArray().Should().ContainSingle();
    }
}
