using Dalamud.Configuration;

namespace ChildSafety;

public sealed class PluginConfig : IPluginConfiguration
{
    private readonly object gate = new();

    public int Version { get; set; } = 2;

    public string ServerUrl { get; set; } = "";

    public string Token { get; set; } = "";

    public List<string> Words { get; set; } = [];

    public List<string> Patterns { get; set; } = [];

    public static PluginConfig CreateDefault() => new()
    {
        Words = [.. DefaultWordList.Words],
        Patterns = [.. DefaultWordList.Patterns],
    };

    public bool Normalize()
    {
        lock (this.gate)
        {
            var changed = false;
            this.ServerUrl ??= "";
            this.Token ??= "";
            if (this.Words is null)
            {
                this.Words = [.. DefaultWordList.Words];
                changed = true;
            }

            if (this.Patterns is null)
            {
                this.Patterns = [.. DefaultWordList.Patterns];
                changed = true;
            }
            else if (this.Version < 2 && this.Patterns.Count > 0)
            {
                foreach (var pattern in DefaultWordList.PatternsAddedInVersion2)
                {
                    if (this.Patterns.Contains(pattern))
                        continue;

                    this.Patterns.Add(pattern);
                    changed = true;
                }
            }

            if (this.Version != 2)
            {
                this.Version = 2;
                changed = true;
            }

            return changed;
        }
    }

    public (string Url, string Token) Snapshot()
    {
        lock (this.gate)
            return (this.ServerUrl ?? "", this.Token ?? "");
    }

    public void CopyEditor(out string url, out string token, out string words, out string patterns)
    {
        lock (this.gate)
        {
            url = this.ServerUrl ?? "";
            token = this.Token ?? "";
            words = string.Join('\n', this.Words ?? []);
            patterns = string.Join('\n', this.Patterns ?? []);
        }
    }

    public void Update(string url, string token, List<string> words, List<string> patterns)
    {
        lock (this.gate)
        {
            this.ServerUrl = url;
            this.Token = token;
            this.Words = words;
            this.Patterns = patterns;
        }
    }
}
