using ChildSafety.Server;

namespace ChildSafety.Tests;

public class ChannelColorTests
{
    [Theory]
    [InlineData("Say", "#ffffff", "#1d1a16")]
    [InlineData("Yell", "#ffff00", "#1d1a16")]
    [InlineData("Shout", "#ff4500", "#1d1a16")]
    [InlineData("Alliance", "#ff4500", "#1d1a16")]
    [InlineData("TellIncoming", "#ff69b4", "#1d1a16")]
    [InlineData("TellOutgoing", "#ff69b4", "#1d1a16")]
    [InlineData("Party", "#1e90ff", "#1d1a16")]
    [InlineData("CrossParty", "#1e90ff", "#1d1a16")]
    [InlineData("Ls1", "#228b22", "#1d1a16")]
    [InlineData("Ls8", "#228b22", "#1d1a16")]
    [InlineData("CrossLinkShell1", "#1e90ff", "#1d1a16")]
    [InlineData("CrossLinkShell8", "#1e90ff", "#1d1a16")]
    [InlineData("FreeCompany", "#00bfff", "#1d1a16")]
    [InlineData("FreeCompanyAnnouncement", "#00bfff", "#1d1a16")]
    [InlineData("NoviceNetwork", "#8b4513", "#ffffff")]
    [InlineData("CustomEmote", "#8b4513", "#ffffff")]
    [InlineData("StandardEmote", "#8b4513", "#ffffff")]
    [InlineData("PvPTeam", "#f4a460", "#1d1a16")]
    [InlineData("Sign", "#f7f3eb", "#1d1a16")]
    public void Stored_channels_use_the_game_default(string channel, string background, string ink)
    {
        Assert.Equal(background, Channels.Background(channel));
        Assert.Equal(ink, Channels.Ink(channel));
    }

    [Fact]
    public void Flagged_rows_keep_a_red_left_border_on_the_channel_color()
    {
        var html = Dashboard.Render(new DashboardData
        {
            Characters = [],
            SelectedContentId = "",
            Gil = [],
            Flags =
            [
                Row("Say", "flagged say", hidden: true),
            ],
            Chat =
            [
                Row("Yell", "yellow line", hidden: false),
                Row("TellIncoming", "hidden tell", hidden: true),
            ],
        });

        Assert.Contains(".flag { border-left: 4px solid #c62828; }", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"flag\" style=\"background:#ffffff;color:#1d1a16\">", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"line\" style=\"background:#ffff00;color:#1d1a16\">", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"line flag\" style=\"background:#ff69b4;color:#1d1a16\">", html, StringComparison.Ordinal);
    }

    private static ChatRow Row(string channel, string text, bool hidden) => new()
    {
        Utc = DateTimeOffset.Parse("2026-12-06T20:15:00Z"),
        ContentId = "100",
        Character = "Freakachu Mcnublet",
        Channel = channel,
        Sender = "Someone",
        Text = text,
        Hidden = hidden,
        Direction = ChatDirection.Received,
    };
}
