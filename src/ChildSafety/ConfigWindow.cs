using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;

namespace ChildSafety;

public sealed class ConfigWindow
{
    private readonly PluginConfig config;
    private readonly FilterHolder filters;
    private readonly Spool spool;
    private readonly IDalamudPluginInterface pluginInterface;
    private bool open;
    private bool loaded;
    private string url = "";
    private string token = "";
    private string words = "";
    private string patterns = "";
    private string status = "";

    public ConfigWindow(PluginConfig config, FilterHolder filters, Spool spool, IDalamudPluginInterface pluginInterface)
    {
        this.config = config;
        this.filters = filters;
        this.spool = spool;
        this.pluginInterface = pluginInterface;
    }

    public void Open()
    {
        this.open = true;
        this.loaded = false;
    }

    public void Draw()
    {
        if (!this.open)
        {
            this.loaded = false;
            return;
        }

        if (!this.loaded)
        {
            this.config.CopyEditor(out this.url, out this.token, out this.words, out this.patterns);
            this.loaded = true;
        }

        ImGui.SetNextWindowSize(new Vector2(560, 700), ImGuiCond.FirstUseEver);
        if (!ImGui.Begin("Child Safety", ref this.open))
        {
            ImGui.End();
            return;
        }

        ImGui.TextWrapped("A match on player chat other than free company is hidden. Battle, system, and duty text stay visible. Party finder listings that match are hidden. This plugin does not kick, mute, or report anyone.");
        ImGui.Spacing();
        ImGui.TextUnformatted($"Waiting to upload: {this.spool.ChatWaiting} chat, {this.spool.GilWaiting} gil.");
        ImGui.Spacing();
        ImGui.TextUnformatted("Home server address");
        ImGui.InputText("##server", ref this.url, 512);
        ImGui.TextUnformatted("Token");
        ImGui.InputText("##token", ref this.token, 256, ImGuiInputTextFlags.Password);
        ImGui.Spacing();
        ImGui.TextUnformatted("Words, one per line. A word matches as a whole word.");
        ImGui.InputTextMultiline("##words", ref this.words, 32000, new Vector2(-1, 180));
        ImGui.TextUnformatted("Patterns, one regular expression per line. Up to 200 words and 40 patterns.");
        ImGui.InputTextMultiline("##patterns", ref this.patterns, 8000, new Vector2(-1, 100));
        foreach (var error in this.filters.Current.PatternErrors)
            ImGui.TextWrapped(error);

        if (ImGui.Button("Save"))
            this.Save();

        if (!string.IsNullOrEmpty(this.status))
        {
            ImGui.Spacing();
            ImGui.TextWrapped(this.status);
        }

        ImGui.End();
    }

    private void Save()
    {
        var decision = LanAddress.Inspect(this.url);
        if (!decision.AllowSave)
        {
            this.status = decision.Message;
            return;
        }

        var wordList = SplitLines(this.words);
        var patternList = SplitLines(this.patterns);
        this.config.Update(this.url.Trim(), this.token.Trim(), wordList, patternList);
        this.pluginInterface.SavePluginConfig(this.config);
        var filter = WordFilter.Create(wordList, patternList);
        this.filters.Replace(filter);
        this.status = string.IsNullOrEmpty(decision.Message) ? "Saved." : decision.Message;
    }

    private static List<string> SplitLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
}
