using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using ChildSafety.Server;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace ChildSafety.Tests;

public class ServerTests
{
    [Fact]
    public async Task Dashboard_flags_only_private_channels_and_keeps_gil_labels()
    {
        var dir = Path.Combine(Path.GetTempPath(), "child-safety-server-" + Guid.NewGuid().ToString("n"));
        var port = FreePort();
        var token = "home-token";
        var options = new ServerOptions
        {
            Addresses = [IPAddress.Loopback],
            Port = port,
            Token = token,
            DataDirectory = dir,
        };

        var app = ServerHost.Build(options);
        await app.StartAsync();
        try
        {
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses;
            Assert.NotNull(addresses);
            Assert.NotEmpty(addresses);
            Assert.All(addresses, address =>
            {
                Assert.DoesNotContain("0.0.0.0", address);
                Assert.DoesNotContain("[::]", address);
            });

            var baseUri = new Uri($"http://127.0.0.1:{port}");
            using var anon = new HttpClient { BaseAddress = baseUri };
            var denied = await anon.PostAsJsonAsync(Api.Chat, new ChatBatch(), RecordJson.Options);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            var anonPage = await anon.GetStringAsync("/");
            Assert.DoesNotContain("id=\"flags\"", anonPage);

            using var authed = new HttpClient { BaseAddress = baseUri };
            authed.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            var now = DateTimeOffset.Parse("2026-12-06T20:15:00Z");
            var chat = new ChatBatch
            {
                Records =
                [
                    Line(now, "Say", "Villain", "flag-say", true),
                    Line(now, "Shout", "Villain", "no-flag-shout", true),
                    Line(now, "Yell", "Villain", "no-flag-yell", true),
                    Line(now, "Alliance", "Villain", "no-flag-alliance", true),
                    Line(now, "NoviceNetwork", "Villain", "no-flag-novice", true),
                    Line(now, "Party", "Villain", "flag-party", true),
                    Line(now, "CrossParty", "Villain", "flag-cross", true),
                    Line(now, "TellIncoming", "Villain", "flag-tell", true),
                    Line(now, "Ls1", "Villain", "flag-linkshell", true),
                    Line(now, "CrossLinkShell1", "Villain", "flag-cwls", true),
                    Line(now, "Party", "Friend", "party-visible", false),
                    Line(now, "Shout", "Kid Name", "child-shout", true, ChatDirection.Sent),
                    Line(now, "", "Villain", "should-not-store", true),
                ],
            };
            var uploaded = await authed.PostAsJsonAsync(Api.Chat, chat, RecordJson.Options);
            Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
            var accept = await uploaded.Content.ReadFromJsonAsync<AcceptResponse>(RecordJson.Options);
            Assert.NotNull(accept);
            Assert.Contains(chat.Records[0].Id, accept.Accepted);
            Assert.Contains(chat.Records[^1].Id, accept.Rejected);

            var duplicate = await authed.PostAsJsonAsync(Api.Chat, new ChatBatch { Records = [chat.Records[0]] }, RecordJson.Options);
            Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);

            var gilId = Guid.NewGuid();
            var gil = new GilBatch
            {
                Records =
                [
                    new GilUpload
                    {
                        Id = gilId,
                        Utc = now,
                        ContentId = "100",
                        Character = "Kid Name",
                        Delta = -42,
                        Balance = 1000,
                        Reason = "teleport-to-limsa",
                    },
                    new GilUpload
                    {
                        Id = Guid.NewGuid(),
                        Utc = now,
                        ContentId = "100",
                        Character = "Kid Name",
                        Delta = -5200,
                        Balance = 4800,
                        Reason = Gil.MarketBoard,
                        ItemId = 123,
                        ItemName = "Potion",
                        Quantity = 2,
                        PricePerUnit = 2500,
                        Tax = 200,
                    },
                ],
            };
            Assert.Equal(HttpStatusCode.OK, (await authed.PostAsJsonAsync(Api.Gil, gil, RecordJson.Options)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await authed.PostAsJsonAsync(Api.Gil, new GilBatch { Records = [gil.Records[0]] }, RecordJson.Options)).StatusCode);

            using var handler = new HttpClientHandler { UseCookies = true, AllowAutoRedirect = true };
            using var browser = new HttpClient(handler) { BaseAddress = baseUri };
            var login = await browser.PostAsync("/login", new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token }));
            login.EnsureSuccessStatusCode();
            var html = await browser.GetStringAsync("/");
            var flags = Section(html, "flags");
            var log = Section(html, "chat");
            var ledger = Section(html, "gil");

            Assert.Contains("flag-say", flags);
            Assert.Contains("flag-party", flags);
            Assert.Contains("flag-cross", flags);
            Assert.Contains("flag-tell", flags);
            Assert.Contains("flag-linkshell", flags);
            Assert.Contains("flag-cwls", flags);
            Assert.DoesNotContain("no-flag-shout", flags);
            Assert.DoesNotContain("no-flag-yell", flags);
            Assert.DoesNotContain("no-flag-alliance", flags);
            Assert.DoesNotContain("no-flag-novice", flags);
            Assert.DoesNotContain("party-visible", flags);
            Assert.DoesNotContain("child-shout", flags);
            Assert.DoesNotContain("should-not-store", flags);

            Assert.Contains("no-flag-shout", log);
            Assert.Contains("child-shout", log);
            Assert.Contains("party-visible", log);
            Assert.Contains("flag-say", log);
            Assert.DoesNotContain("should-not-store", log);
            Assert.Equal(1, Count(log, "flag-say"));

            Assert.Contains("data-reason=\"unlabeled\"", ledger);
            Assert.Contains("data-reason=\"market-board\"", ledger);
            Assert.Contains("Potion", ledger);
            Assert.Contains("2,500", ledger);
            Assert.DoesNotContain("teleport-to-limsa", ledger);
            Assert.Equal(1, Count(ledger, "-42"));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    private static ChatUpload Line(DateTimeOffset utc, string channel, string sender, string text, bool hidden, string? direction = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Utc = utc,
            ContentId = "100",
            Character = "Kid Name",
            Channel = channel,
            Sender = sender,
            Text = text,
            Hidden = hidden,
            Direction = direction ?? ChatDirection.Received,
        };

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string Section(string html, string id)
    {
        var marker = $"<section id=\"{id}\">";
        var start = html.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, id);
        var next = html.IndexOf("<section ", start + marker.Length, StringComparison.Ordinal);
        if (next < 0)
            next = html.IndexOf("</section>", start, StringComparison.Ordinal);
        return html[start..next];
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
