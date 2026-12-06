using System.Globalization;
using Dalamud.Game.Chat;
using Dalamud.Game.Gui.PartyFinder.Types;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Lumina.Text.ReadOnly;

namespace ChildSafety;

/// <summary>
/// Hides a matched line on player chat other than free company, and hides a matched party finder listing.
/// Does not mask text, and does not kick, mute, or report anyone.
/// </summary>
public sealed class ChatGuard
{
    private readonly IPlayerState player;
    private readonly IPluginLog log;
    private readonly Spool spool;
    private readonly FilterHolder filters;

    public ChatGuard(IPlayerState player, IPluginLog log, Spool spool, FilterHolder filters)
    {
        this.player = player;
        this.log = log;
        this.spool = spool;
        this.filters = filters;
    }

    public void OnChat(IHandleableChatMessage message)
    {
        try
        {
            var channel = message.LogKind.ToString();
            var text = Plain(message.OriginalMessage, message.Message);
            var sender = Plain(message.OriginalSender, message.Sender);
            var character = this.player.CharacterName ?? "";
            var matched = Channels.IsFiltered(channel) && this.filters.Current.IsMatch(text);
            var decision = ChatLogPolicy.Decide(channel, sender, character, matched);
            if (decision.Hide)
                message.PreventOriginal();

            if (!decision.Record)
                return;

            this.spool.AppendChat(new ChatUpload
            {
                Id = Guid.NewGuid(),
                Utc = DateTimeOffset.UtcNow,
                ContentId = this.player.ContentId.ToString(CultureInfo.InvariantCulture),
                Character = character,
                Channel = channel,
                Sender = sender,
                Text = text,
                Hidden = decision.Hide,
                Direction = decision.Direction,
            });
        }
        catch (Exception ex)
        {
            this.log.Error(ex, "Chat handling failed");
        }
    }

    public void OnListing(IPartyFinderListing listing, IPartyFinderListingEventArgs args)
    {
        try
        {
            var filter = this.filters.Current;
            var name = listing.Name.TextValue ?? "";
            var description = listing.Description.TextValue ?? "";
            if (filter.IsMatch(name) || filter.IsMatch(description))
                args.Visible = false;
        }
        catch (Exception ex)
        {
            this.log.Error(ex, "Party finder handling failed");
        }
    }

    private static string Plain(ReadOnlySeString original, SeString current)
    {
        var text = original.ExtractText();
        if (!string.IsNullOrEmpty(text))
            return text;

        return current.TextValue ?? "";
    }
}
