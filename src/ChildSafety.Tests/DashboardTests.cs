using ChildSafety.Server;

namespace ChildSafety.Tests;

public class DashboardTests
{
    [Fact]
    public void Chat_and_gil_render_outside_the_character_menu()
    {
        var html = Dashboard.Render(Sample());
        var menu = html.IndexOf("</select>", StringComparison.Ordinal);
        var chat = html.IndexOf("id=\"chat\"", StringComparison.Ordinal);
        var gil = html.IndexOf("id=\"gil\"", StringComparison.Ordinal);
        Assert.True(menu >= 0 && menu < chat && chat < gil);
        Assert.Contains("<h1>overwatch</h1>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Child safety", html, StringComparison.Ordinal);
        Assert.Contains("hello there", html, StringComparison.Ordinal);
        Assert.Contains("Someone", html, StringComparison.Ordinal);
        Assert.Contains("Say", html, StringComparison.Ordinal);
        Assert.Contains("style=\"--row:#ffffff;--ink:#1d1a16;--row-dark:#34322e;--ink-dark:#f3efe6\"", html, StringComparison.Ordinal);
        Assert.Contains(".flag { border-left: 4px solid #c62828; }", html, StringComparison.Ordinal);
        Assert.Contains("localStorage.getItem(\"overwatch-theme\")", html, StringComparison.Ordinal);
        Assert.Contains("data-reason=\"unlabeled\"", html, StringComparison.Ordinal);
        Assert.Contains("-42", html, StringComparison.Ordinal);
    }

    private static DashboardData Sample() => new()
    {
        Characters = [new CharacterOption { ContentId = "100", Name = "Freakachu Mcnublet" }],
        SelectedContentId = "100",
        Flags = [],
        Chat =
        [
            new ChatRow
            {
                Utc = DateTimeOffset.Parse("2026-12-06T20:15:00Z"),
                ContentId = "100",
                Character = "Freakachu Mcnublet",
                Channel = "Say",
                Sender = "Someone",
                Text = "hello there",
                Hidden = false,
                Direction = ChatDirection.Received,
            },
        ],
        Gil =
        [
            new GilRow
            {
                Utc = DateTimeOffset.Parse("2026-12-06T20:15:00Z"),
                ContentId = "100",
                Character = "Freakachu Mcnublet",
                Delta = -42,
                Balance = 1000,
                Reason = Gil.Unlabeled,
                ItemId = null,
                ItemName = null,
                Quantity = null,
                PricePerUnit = null,
                Tax = null,
            },
        ],
    };
}
