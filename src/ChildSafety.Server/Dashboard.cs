using System.Globalization;
using System.Net;
using System.Text;
using ChildSafety;

namespace ChildSafety.Server;

public static class Dashboard
{
    private static readonly TimeZoneInfo Zone = ResolveZone();

    public static string Login(bool failed)
    {
        var message = failed
            ? "<p class=\"error\">That token does not match.</p>"
            : "<p>Enter the token from the server's data folder.</p>";
        return Page(
            "Sign in",
            $"""
            <section class="panel">
              <h1>Child safety</h1>
              {message}
              <form method="post" action="/login">
                <label for="token">Token</label>
                <input id="token" name="token" type="password" autocomplete="current-password" required>
                <button type="submit">Sign in</button>
              </form>
            </section>
            """,
            refresh: false);
    }

    public static string Render(DashboardData data)
    {
        var body = new StringBuilder();
        body.Append("""
            <header>
              <h1>Child safety</h1>
              <p>Chat log and gil ledger from the kids' clients on this home network.</p>
              <a href="/logout">Sign out</a>
            </header>
            """);
        body.Append(CharacterForm(data));
        body.Append("""<section id="flags"><h2>Flags</h2>""");
        body.Append("<p class=\"note\">A hidden message is flagged only for tell, party (including cross-world party), say, and linkshell. Shout, yell, alliance, Novice Network, and party finder listings are not flagged. Matching party finder listings are hidden on the child's client and are not listed here.</p>");
        if (data.Flags.Count == 0)
        {
            body.Append("<p>No flagged messages.</p>");
        }
        else
        {
            foreach (var row in data.Flags)
            {
                body.Append("<article class=\"flag\">");
                body.Append("<p class=\"meta\">");
                body.Append(Encode(FormatTime(row.Utc)));
                body.Append(" · ");
                body.Append(Encode(DisplayCharacter(row.Character)));
                body.Append(" · ");
                body.Append(Encode(Channels.Display(row.Channel)));
                body.Append(" · ");
                body.Append(Encode(row.Sender));
                body.Append("</p><p class=\"text\">");
                body.Append(Encode(row.Text));
                body.Append("</p></article>");
            }
        }

        body.Append("</section><section id=\"chat\"><h2>Chat log</h2>");
        body.Append("<table><thead><tr><th>Time (");
        body.Append(Encode(ZoneLabel));
        body.Append(")</th><th>Character</th><th>Direction</th><th>Channel</th><th>Sender</th><th>Text</th><th>Hidden</th></tr></thead><tbody>");
        if (data.Chat.Count == 0)
            body.Append("<tr><td colspan=\"7\">No chat records.</td></tr>");
        foreach (var row in data.Chat)
        {
            body.Append("<tr><td>");
            body.Append(Encode(FormatTime(row.Utc)));
            body.Append("</td><td>");
            body.Append(Encode(DisplayCharacter(row.Character)));
            body.Append("</td><td>");
            body.Append(row.Direction == ChatDirection.Sent ? "Sent" : "Received");
            body.Append("</td><td>");
            body.Append(Encode(Channels.Display(row.Channel)));
            body.Append("</td><td>");
            body.Append(Encode(row.Sender));
            body.Append("</td><td class=\"text\">");
            body.Append(Encode(row.Text));
            body.Append("</td><td>");
            body.Append(row.Hidden ? "Yes" : "No");
            body.Append("</td></tr>");
        }

        body.Append("</tbody></table></section><section id=\"gil\"><h2>Gil ledger</h2>");
        body.Append("<p class=\"note\">Market board buys are labeled. Other wallet changes, including repairs, teleports, and trades, stay unlabeled.</p>");
        body.Append("<table><thead><tr><th>Time (");
        body.Append(Encode(ZoneLabel));
        body.Append(")</th><th>Character</th><th>Change</th><th>Balance</th><th>Reason</th></tr></thead><tbody>");
        if (data.Gil.Count == 0)
            body.Append("<tr><td colspan=\"5\">No gil records.</td></tr>");
        foreach (var row in data.Gil)
        {
            body.Append("<tr data-reason=\"");
            body.Append(Encode(row.Reason));
            body.Append("\"><td>");
            body.Append(Encode(FormatTime(row.Utc)));
            body.Append("</td><td>");
            body.Append(Encode(DisplayCharacter(row.Character)));
            body.Append("</td><td>");
            body.Append(Encode(FormatGil(row.Delta)));
            body.Append("</td><td>");
            body.Append(row.Balance is null ? "—" : Encode(row.Balance.Value.ToString("N0", CultureInfo.InvariantCulture)));
            body.Append("</td><td>");
            body.Append(Encode(GilReason(row)));
            body.Append("</td></tr>");
        }

        body.Append("</tbody></table></section>");
        return Page("Child safety", body.ToString(), refresh: true);
    }

    private static string CharacterForm(DashboardData data)
    {
        var html = new StringBuilder();
        html.Append("<form method=\"get\" action=\"/\"><label for=\"character\">Character</label><select id=\"character\" name=\"character\"><option value=\"\">All</option>");
        foreach (var character in data.Characters)
        {
            var selected = character.ContentId == data.SelectedContentId ? " selected" : "";
            html.Append("<option value=\"");
            html.Append(Encode(character.ContentId));
            html.Append('"');
            html.Append(selected);
            html.Append('>');
            html.Append(Encode(DisplayCharacter(character.Name)));
            html.Append("</option>");
        }

        html.Append("<button type=\"submit\">Show</button></form>");
        return html.ToString();
    }

    private static string GilReason(GilRow row)
    {
        if (row.Reason != Gil.MarketBoard)
            return "Unlabeled";

        var name = string.IsNullOrWhiteSpace(row.ItemName) ? "item " + row.ItemId : row.ItemName;
        var quantity = row.Quantity?.ToString(CultureInfo.InvariantCulture) ?? "?";
        var price = row.PricePerUnit?.ToString("N0", CultureInfo.InvariantCulture) ?? "?";
        var tax = row.Tax?.ToString("N0", CultureInfo.InvariantCulture) ?? "?";
        return "Market board: " + name + " × " + quantity + " at " + price + " gil, tax " + tax;
    }

    private static string FormatGil(long value)
    {
        var number = value.ToString("N0", CultureInfo.InvariantCulture);
        return value > 0 ? "+" + number : number;
    }

    private static string DisplayCharacter(string name) => string.IsNullOrWhiteSpace(name) ? "(unnamed)" : name;

    private static string FormatTime(DateTimeOffset utc)
    {
        var local = TimeZoneInfo.ConvertTime(utc, Zone);
        return local.ToString("MMM d, yyyy, h:mm tt", CultureInfo.GetCultureInfo("en-US")) + " " + ZoneLabel;
    }

    private static string ZoneLabel => Zone.Equals(TimeZoneInfo.Utc) ? "UTC" : "ET";

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "America/New_York", "Eastern Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
                return zone;
        }

        return TimeZoneInfo.Utc;
    }

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? "");

    private static string Page(string title, string body, bool refresh)
    {
        var refreshTag = refresh ? "<meta http-equiv=\"refresh\" content=\"20\">" : "";
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex">
            {{refreshTag}}
            <title>{{Encode(title)}}</title>
            <style>
              :root { color-scheme: light; }
              body { margin: 0; font: 16px/1.45 "Segoe UI", sans-serif; background: #f4f1ea; color: #1c1915; }
              header, main, section.panel { max-width: 1100px; margin: 0 auto; padding: 1.25rem 1.25rem 0; }
              h1 { font-size: 1.6rem; margin: 0 0 0.25rem; }
              h2 { font-size: 1.15rem; margin: 0 0 0.5rem; }
              a { color: #1f4e79; }
              form { display: flex; gap: 0.75rem; align-items: end; margin: 1rem 0; }
              label { display: block; font-size: 0.85rem; }
              input, select, button { font: inherit; padding: 0.4rem 0.55rem; }
              button { background: #1f4e79; color: white; border: 0; border-radius: 4px; }
              section { margin: 0 0 1.5rem; }
              .note { color: #4a453c; }
              .error { color: #8a1f1f; }
              .flag { background: #fff; border-left: 4px solid #a15c07; padding: 0.6rem 0.8rem; margin: 0.5rem 0; }
              .meta { margin: 0; color: #4a453c; font-size: 0.9rem; }
              .text { white-space: pre-wrap; margin: 0.35rem 0 0; }
              table { width: 100%; border-collapse: collapse; background: #fff; }
              th, td { text-align: left; vertical-align: top; padding: 0.45rem 0.55rem; border-bottom: 1px solid #e4ded2; }
              th { background: #ebe6dc; }
            </style>
            </head>
            <body>
            <main>
            {{body}}
            </main>
            </body>
            </html>
            """;
    }
}
