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
            "overwatch",
            $"""
            <section class="panel">
              <div class="actions"><button type="button" id="theme" class="theme" aria-pressed="false">Dark mode</button></div>
              <h1>overwatch</h1>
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
              <div>
                <h1>overwatch</h1>
                <p class="lede">Chat log and gil ledger from the kids' clients on this home network.</p>
              </div>
              <div class="actions">
                <button type="button" id="theme" class="theme" aria-pressed="false">Dark mode</button>
                <a class="signout" href="/logout">Sign out</a>
              </div>
            </header>
            """);
        body.Append(CharacterForm(data));

        body.Append("""<section id="flags"><h2>Flags</h2>""");
        body.Append("<p class=\"note\">A hidden message is flagged only for tell, party (including cross-world party), say, and linkshell. Shout, yell, alliance, Novice Network, and party finder listings are not flagged. Matching party finder listings are hidden on the child's client and are not listed here.</p>");
        if (data.Flags.Count == 0)
        {
            body.Append("<p class=\"empty\">No flagged messages.</p>");
        }
        else
        {
            foreach (var row in data.Flags)
                body.Append(ChatLine(row, "flag"));
        }

        body.Append("</section><section id=\"chat\"><h2>Chat log</h2>");
        if (data.Chat.Count == 0)
        {
            body.Append("<p class=\"empty\">No chat records.</p>");
        }
        else
        {
            body.Append("<ul class=\"log\">");
            foreach (var row in data.Chat)
                body.Append(ChatLine(row, "line"));
            body.Append("</ul>");
        }

        body.Append("</section><section id=\"gil\"><h2>Gil ledger</h2>");
        body.Append("<p class=\"note\">Market board buys are labeled. Other wallet changes, including repairs, teleports, and trades, stay unlabeled.</p>");
        if (data.Gil.Count == 0)
        {
            body.Append("<p class=\"empty\">No gil records.</p>");
        }
        else
        {
            body.Append("<table><thead><tr><th>Time (");
            body.Append(Encode(ZoneLabel));
            body.Append(")</th><th>Character</th><th>Change</th><th>Balance</th><th>Reason</th></tr></thead><tbody>");
            foreach (var row in data.Gil)
            {
                var sign = row.Delta > 0 ? "up" : "down";
                body.Append("<tr data-reason=\"");
                body.Append(Encode(row.Reason));
                body.Append("\"><td>");
                body.Append(Encode(FormatTime(row.Utc)));
                body.Append("</td><td>");
                body.Append(Encode(DisplayCharacter(row.Character)));
                body.Append("</td><td class=\"num ");
                body.Append(sign);
                body.Append("\">");
                body.Append(Encode(FormatGil(row.Delta)));
                body.Append("</td><td class=\"num\">");
                body.Append(row.Balance is null ? "—" : Encode(row.Balance.Value.ToString("N0", CultureInfo.InvariantCulture)));
                body.Append("</td><td>");
                body.Append(Encode(GilReason(row)));
                body.Append("</td></tr>");
            }

            body.Append("</tbody></table>");
        }

        body.Append("</section>");
        return Page("overwatch", body.ToString(), refresh: true);
    }

    private static string ChatLine(ChatRow row, string kind)
    {
        var html = new StringBuilder();
        var flagged = kind == "flag" || row.Flagged;
        html.Append("<article class=\"");
        html.Append(kind == "line" && flagged ? "line flag" : kind);
        html.Append("\" style=\"");
        html.Append(Channels.RowStyle(row.Channel));
        html.Append("\"><p class=\"meta\"><span class=\"when\">");
        html.Append(Encode(FormatTime(row.Utc)));
        html.Append("</span> <span class=\"channel\">");
        html.Append(Encode(Channels.Display(row.Channel)));
        html.Append("</span> <span class=\"sender\">");
        html.Append(Encode(row.Sender));
        html.Append("</span> <span class=\"who\">");
        html.Append(Encode(DisplayCharacter(row.Character)));
        html.Append("</span> <span class=\"dir\">");
        html.Append(row.Direction == ChatDirection.Sent ? "Sent" : "Received");
        html.Append("</span>");
        if (row.Hidden)
            html.Append(" <span class=\"hidden\">Hidden</span>");
        html.Append("</p><p class=\"text\">");
        html.Append(Encode(row.Text));
        html.Append("</p></article>");
        return html.ToString();
    }

    private static string CharacterForm(DashboardData data)
    {
        var html = new StringBuilder();
        html.Append("<form class=\"filter\" method=\"get\" action=\"/\"><label for=\"character\">Character</label><select id=\"character\" name=\"character\"><option value=\"\">All</option>");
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

        html.Append("</select><button type=\"submit\">Show</button></form>");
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
            <script>
              try {
                if (localStorage.getItem("overwatch-theme") === "dark")
                  document.documentElement.classList.add("dark");
              } catch (e) {}
            </script>
            <style>
              :root { color-scheme: light; }
              html.dark { color-scheme: dark; }
              body { margin: 0; background: #f3efe6; color: #1d1a16; font: 16px/1.5 "Segoe UI", "Helvetica Neue", sans-serif; }
              html.dark body { background: #1c1a17; color: #f3efe6; }
              main { max-width: 920px; margin: 0 auto; padding: 1.5rem 1.25rem 3rem; }
              header { display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem; margin-bottom: 1.25rem; }
              .actions { display: flex; align-items: center; gap: 0.75rem; }
              h1 { font-size: 1.8rem; line-height: 1.1; margin: 0; }
              h2 { font-size: 1.05rem; margin: 0 0 0.65rem; }
              .lede, .note, .empty { color: #5c564c; }
              html.dark .lede, html.dark .note, html.dark .empty, html.dark label { color: #c4bdb0; }
              .lede { margin: 0.3rem 0 0; }
              a { color: #1f4e79; }
              html.dark a { color: #9ec5ea; }
              .signout { white-space: nowrap; }
              form.filter, section.panel form { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; }
              form.filter, section.panel { background: #fff; border: 1px solid #e3dccf; border-radius: 10px; }
              form.filter { padding: 0.85rem 1rem; }
              html.dark form.filter, html.dark section.panel { background: #26231e; border-color: #3a362f; }
              label { display: block; font-size: 0.85rem; color: #5c564c; }
              input, select, button { font: inherit; color: #1d1a16; }
              select, input { display: block; margin-top: 0.2rem; min-width: 16rem; padding: 0.45rem 0.55rem; background: #fff; border: 1px solid #cfc6b8; border-radius: 6px; }
              html.dark select, html.dark input { background: #1c1a17; color: #f3efe6; border-color: #4a453c; }
              button { background: #1f4e79; color: #fff; border: 0; border-radius: 6px; padding: 0.5rem 0.85rem; cursor: pointer; }
              button.theme { background: transparent; color: #1f4e79; border: 1px solid #1f4e79; }
              html.dark button.theme { color: #d7e8f7; border-color: #9ec5ea; background: transparent; }
              section { margin-top: 1.75rem; }
              section.panel { margin-top: 0; padding: 1.25rem; }
              section.panel .actions { justify-content: flex-end; margin-bottom: 0.75rem; }
              .log { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.65rem; }
              #flags article + article { margin-top: 0.65rem; }
              .line, .flag { background: var(--row); color: var(--ink); border: 1px solid rgba(0, 0, 0, 0.14); border-radius: 10px; padding: 0.75rem 0.9rem; }
              html.dark .line, html.dark .flag { background: var(--row-dark); color: var(--ink-dark); border-color: rgba(255, 255, 255, 0.14); }
              .flag { border-left: 4px solid #c62828; }
              html.dark .flag { border-left: 4px solid #c62828; }
              .meta { margin: 0; font-size: 0.92rem; }
              .channel, .sender { font-weight: 600; }
              .channel { display: inline-block; margin-right: 0.35rem; padding: 0.05rem 0.4rem; border: 1px solid currentColor; border-radius: 999px; }
              .hidden { color: #8a1f1f; font-weight: 600; }
              html.dark .hidden, html.dark .error { color: #ffb4ae; }
              .text { margin: 0.4rem 0 0; white-space: pre-wrap; font-size: 1.05rem; }
              table { width: 100%; border-collapse: collapse; background: #fff; border: 1px solid #e3dccf; border-radius: 10px; overflow: hidden; }
              html.dark table { background: #26231e; border-color: #3a362f; }
              th, td { text-align: left; vertical-align: top; padding: 0.6rem 0.75rem; border-bottom: 1px solid #eee7dc; }
              html.dark th, html.dark td { border-bottom-color: #3a362f; }
              th { background: #f7f3eb; font-size: 0.82rem; }
              html.dark th { background: #2e2a24; }
              td.num { font-variant-numeric: tabular-nums; white-space: nowrap; }
              td.up { color: #1d5c32; }
              td.down { color: #8a1f1f; }
              html.dark td.up { color: #8dcea8; }
              html.dark td.down { color: #f0a0a0; }
              .error { color: #8a1f1f; }
            </style>
            </head>
            <body>
            <main>
            {{body}}
            </main>
            <script>
              (function () {
                var key = "overwatch-theme";
                var root = document.documentElement;
                var button = document.getElementById("theme");
                if (!button) return;
                function label() {
                  var dark = root.classList.contains("dark");
                  button.textContent = dark ? "Light mode" : "Dark mode";
                  button.setAttribute("aria-pressed", dark ? "true" : "false");
                }
                label();
                button.addEventListener("click", function () {
                  var dark = !root.classList.contains("dark");
                  root.classList.toggle("dark", dark);
                  try {
                    localStorage.setItem(key, dark ? "dark" : "light");
                  } catch (e) {}
                  label();
                });
              })();
            </script>
            </body>
            </html>
            """;
    }
}
