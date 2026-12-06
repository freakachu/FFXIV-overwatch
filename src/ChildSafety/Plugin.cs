using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace ChildSafety;

public sealed class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IChatGui chat;
    private readonly IPartyFinderGui partyFinder;
    private readonly ICommandManager commands;
    private readonly GilWatcher gil;
    private readonly HomeUploader uploader;
    private readonly ConfigWindow window;
    private readonly ChatGuard chatGuard;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        IChatGui chat,
        IPartyFinderGui partyFinder,
        IGameInventory inventory,
        IMarketBoard market,
        IPlayerState player,
        IFramework framework,
        IPluginLog log,
        ICommandManager commands,
        IDataManager data)
    {
        this.pluginInterface = pluginInterface;
        this.chat = chat;
        this.partyFinder = partyFinder;
        this.commands = commands;

        var config = pluginInterface.GetPluginConfig() as PluginConfig ?? PluginConfig.CreateDefault();
        config.Normalize();
        if (pluginInterface.GetPluginConfig() is null)
            pluginInterface.SavePluginConfig(config);

        var spool = new Spool(Path.Combine(pluginInterface.ConfigDirectory.FullName, "spool"));
        var filters = new FilterHolder(WordFilter.Create(config.Words, config.Patterns));
        this.chatGuard = new ChatGuard(player, log, spool, filters);
        this.gil = new GilWatcher(inventory, market, framework, data, player, log, spool);
        this.uploader = new HomeUploader(config, spool, log);
        this.window = new ConfigWindow(config, filters, spool, pluginInterface);

        this.chat.ChatMessage += this.chatGuard.OnChat;
        this.partyFinder.ReceiveListing += this.chatGuard.OnListing;
        this.commands.AddHandler("/childsafety", new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Open the child safety word list and home server settings.",
        });
        this.pluginInterface.UiBuilder.Draw += this.window.Draw;
        this.pluginInterface.UiBuilder.OpenConfigUi += this.window.Open;
        this.uploader.Start();
    }

    public void Dispose()
    {
        this.pluginInterface.UiBuilder.Draw -= this.window.Draw;
        this.pluginInterface.UiBuilder.OpenConfigUi -= this.window.Open;
        this.commands.RemoveHandler("/childsafety");
        this.chat.ChatMessage -= this.chatGuard.OnChat;
        this.partyFinder.ReceiveListing -= this.chatGuard.OnListing;
        this.gil.Dispose();
        this.uploader.Dispose();
    }

    private void OnCommand(string command, string args) => this.window.Open();
}
