using System.Text.Json;
namespace JackiVpn.Linux;
public sealed class SetupProgress(string dataDirectory)
{
    private const int Experience=2;
    private string FilePath=>Path.Combine(dataDirectory,"state","setup-experience.json");
    public bool NeedsSetup
    {
        get { try { return JsonSerializer.Deserialize<State>(File.ReadAllText(FilePath))?.Experience != Experience; } catch(Exception ex) when(ex is IOException or System.Text.Json.JsonException) { return true; } }
    }
    public void Complete()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); var pending=FilePath+".new";
        File.WriteAllText(pending,JsonSerializer.Serialize(new State(Experience))); File.Move(pending,FilePath,true);
    }
    private sealed record State(int Experience);
}
