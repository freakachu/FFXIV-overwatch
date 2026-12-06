using ChildSafety.Server;

namespace ChildSafety.Tests;

public class ChannelColorTests
{
    [Theory]
    [InlineData("Say", "#ffffff", "#34322e")]
    [InlineData("Yell", "#fff1a8", "#3f3b20")]
    [InlineData("Shout", "#ffd5c4", "#402c24")]
    [InlineData("Alliance", "#ffd5c4", "#402c24")]
    [InlineData("TellIncoming", "#ffd0e3", "#3f2833")]
    [InlineData("TellOutgoing", "#ffd0e3", "#3f2833")]
    [InlineData("Party", "#d4e4fb", "#1d2d42")]
    [InlineData("CrossParty", "#d4e4fb", "#1d2d42")]
    [InlineData("Ls1", "#c9efff", "#16343f")]
    [InlineData("Ls8", "#c9efff", "#16343f")]
    [InlineData("CrossLinkShell1", "#d4e4fb", "#1d2d42")]
    [InlineData("CrossLinkShell8", "#d4e4fb", "#1d2d42")]
    [InlineData("FreeCompany", "#d5f0d4", "#1c3324")]
    [InlineData("FreeCompanyAnnouncement", "#d5f0d4", "#1c3324")]
    [InlineData("NoviceNetwork", "#edd9c8", "#3b2e26")]
    [InlineData("CustomEmote", "#edd9c8", "#3b2e26")]
    [InlineData("StandardEmote", "#edd9c8", "#3b2e26")]
    [InlineData("PvPTeam", "#f7e4cf", "#3b3126")]
    [InlineData("Sign", "#f7f3eb", "#2a2722")]
    public void Stored_channels_use_softened_colors(string channel, string light, string dark)
    {
        Assert.Equal(light, Channels.Background(channel));
        Assert.Equal(dark, Channels.DarkBackground(channel));
        Assert.Equal(Channels.InkDark, Channels.Ink(channel));
        Assert.Equal(Channels.InkOnDark, Channels.DarkInk(channel));
    }

    [Fact]
    public void Flagged_rows_keep_a_red_left_border_and_dark_mode_persists()
    {
        var html = Dashboard.Render(new DashboardData
        {
            Characters = [],
            SelectedContentId = "",
            Gil = [],
            Flags =
            [
                Row("Say", "flagged say", hidden: true),
                Row("Ls1", "flagged linkshell", hidden: true),
                Row("FreeCompany", "free company", hidden: false),
            ],
            Chat =
            [
                Row("Yell", "yellow line", hidden: false),
                Row("TellIncoming", "hidden tell", hidden: true),
            ],
        });

        Assert.Contains(".flag { border-left: 4px solid #c62828; }", html, StringComparison.Ordinal);
        Assert.Contains("html.dark .flag { border-left: 4px solid #c62828; }", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"flag\" style=\"--row:#ffffff;--ink:#1d1a16;--row-dark:#34322e;--ink-dark:#f3efe6\">", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"flag\" style=\"--row:#c9efff;--ink:#1d1a16;--row-dark:#16343f;--ink-dark:#f3efe6\">", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"flag\" style=\"--row:#d5f0d4;--ink:#1d1a16;--row-dark:#1c3324;--ink-dark:#f3efe6\">", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"line\" style=\"--row:#fff1a8;--ink:#1d1a16;--row-dark:#3f3b20;--ink-dark:#f3efe6\">", html, StringComparison.Ordinal);
        Assert.Contains("<article class=\"line flag\" style=\"--row:#ffd0e3;--ink:#1d1a16;--row-dark:#3f2833;--ink-dark:#f3efe6\">", html, StringComparison.Ordinal);
        Assert.Contains("id=\"theme\"", html, StringComparison.Ordinal);
        Assert.Contains("localStorage.getItem(\"overwatch-theme\")", html, StringComparison.Ordinal);
        Assert.Contains("localStorage.setItem(key, dark ? \"dark\" : \"light\")", html, StringComparison.Ordinal);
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
