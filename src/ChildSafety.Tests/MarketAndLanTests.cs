using System.Net;
using ChildSafety.Server;

namespace ChildSafety.Tests;

public class MarketAndLanTests
{
    [Fact]
    public void Market_board_label_requires_the_full_total()
    {
        var now = DateTimeOffset.Parse("2026-12-06T20:00:00Z");
        var purchase = new PendingPurchase(5, "Potion", 2, 2500, 200, now, false);
        Assert.Equal(5200, purchase.Total);
        Assert.Equal(0, MarketBoardLabeler.MatchIndex(-5200, [purchase], now));
        Assert.Equal(-1, MarketBoardLabeler.MatchIndex(-5000, [purchase], now));
        Assert.Equal(-1, MarketBoardLabeler.MatchIndex(5200, [purchase], now));
        Assert.Equal(-1, MarketBoardLabeler.MatchIndex(-5200, [purchase], now.AddSeconds(21)));

        var zeroTax = new PendingPurchase(5, "Potion", 1, 1000, 0, now, false);
        Assert.Equal(0, MarketBoardLabeler.MatchIndex(-1000, [zeroTax], now));
    }

    [Fact]
    public void Confirmed_purchase_wins_and_a_newer_request_wins_a_tie()
    {
        var now = DateTimeOffset.Parse("2026-12-06T20:00:00Z");
        var olderConfirmed = new PendingPurchase(5, "Potion", 2, 2500, 200, now.AddSeconds(-5), true);
        var newer = new PendingPurchase(5, "Potion", 2, 2500, 200, now, false);
        Assert.Equal(0, MarketBoardLabeler.MatchIndex(-5200, [olderConfirmed, newer], now));

        var olderOpen = olderConfirmed with { Confirmed = false };
        Assert.Equal(1, MarketBoardLabeler.MatchIndex(-5200, [olderOpen, newer], now));
    }

    [Fact]
    public void Item_purchased_confirms_the_matching_request()
    {
        var now = DateTimeOffset.Parse("2026-12-06T20:00:00Z");
        var pending = new List<PendingPurchase>
        {
            new(5, "Potion", 2, 2500, 200, now, false),
        };
        Assert.Equal(0, MarketBoardLabeler.ConfirmIndex(pending, 5, 2));
        Assert.Equal(-1, MarketBoardLabeler.ConfirmIndex(pending, 5, 1));
        pending[0] = pending[0] with { Confirmed = true };
        Assert.Equal(-1, MarketBoardLabeler.ConfirmIndex(pending, 5, 2));
    }

    [Fact]
    public void Private_and_public_addresses()
    {
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("10.1.2.3")));
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("192.168.0.1")));
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("172.16.0.1")));
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("172.31.255.255")));
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("127.0.0.1")));
        Assert.True(LanAddress.IsPrivate(IPAddress.IPv6Loopback));
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("fd00::1")));
        Assert.True(LanAddress.IsPrivate(IPAddress.Parse("::ffff:192.168.1.5")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Parse("172.15.255.255")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Parse("172.32.0.1")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Parse("8.8.8.8")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Parse("1.1.1.1")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Parse("2001:db8::1")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Parse("::ffff:8.8.8.8")));
        Assert.False(LanAddress.IsPrivate(IPAddress.Any));
    }

    [Fact]
    public void Upload_target_must_be_a_lan_origin()
    {
        var saved = LanAddress.Inspect("http://192.168.1.20:8787/logs");
        Assert.True(saved.AllowSave);
        Assert.True(saved.AllowUpload);
        Assert.True(LanAddress.TryUploadOrigin("http://192.168.1.20:8787/logs", out var origin));
        Assert.Equal("http://192.168.1.20:8787/", origin!.AbsoluteUri);

        Assert.False(LanAddress.Inspect("http://8.8.8.8/").AllowSave);
        Assert.False(LanAddress.Inspect("ftp://10.0.0.1/").AllowSave);
        Assert.False(LanAddress.Inspect("http://user:pass@10.0.0.1/").AllowSave);
        Assert.False(LanAddress.Inspect("http://0.0.0.0:8787").AllowSave);
        Assert.True(LanAddress.Inspect("").AllowSave);
        Assert.False(LanAddress.Inspect("").AllowUpload);
        Assert.True(LanAddress.Inspect("http://localhost:8787").AllowUpload);
        Assert.True(LanAddress.Inspect("http://127.0.0.1:8787").AllowUpload);
    }

    [Fact]
    public void Lan_names_and_bare_hostnames_are_home_servers()
    {
        LanAddress.SetResolver(_ => [IPAddress.Parse("8.8.8.8")]);
        try
        {
            foreach (var url in new[]
            {
                "https://arrakis.lan:8787",
                "https://arrakis:8787",
                "https://kids.arrakis.lan:8787",
            })
            {
                var decision = LanAddress.Inspect(url);
                Assert.True(decision.AllowSave, url);
                Assert.True(decision.AllowUpload, url);
                Assert.True(LanAddress.TryUploadOrigin(url, out var origin), url);
                Assert.Equal(url + "/", origin!.AbsoluteUri);
            }

            Assert.False(LanAddress.Inspect("https://example.com:8787").AllowSave);
            Assert.False(LanAddress.Inspect("https://example.com:8787").AllowUpload);
            Assert.False(LanAddress.Inspect("https://arrakis.example.com").AllowSave);
            Assert.False(LanAddress.Inspect("https://arrakis.lan.example.com").AllowSave);
        }
        finally
        {
            LanAddress.SetResolver(null);
        }
    }

    [Fact]
    public void Server_refuses_a_public_bind_and_every_interface()
    {
        var dir = Path.Combine(Path.GetTempPath(), "child-safety-bind-" + Guid.NewGuid().ToString("n"));
        try
        {
            Assert.False(ServerOptions.TryLoad(["--bind", "8.8.8.8", "--data", dir, "--token", "t"], out _, out var error, out _));
            Assert.Contains("Refusing", error);

            Assert.False(ServerOptions.TryLoad(["--bind", "0.0.0.0", "--data", dir, "--token", "t"], out _, out error, out _));
            Assert.Contains("every interface", error);

            Assert.True(ServerOptions.TryLoad(
                ["--bind", "192.168.1.20", "--port", "8787", "--data", dir, "--token", "t"],
                out var options,
                out _,
                out _));
            Assert.NotNull(options);
            Assert.Contains(IPAddress.Parse("192.168.1.20"), options.Addresses);
            Assert.Contains(IPAddress.Loopback, options.Addresses);
            Assert.All(options.Addresses, address => Assert.True(LanAddress.IsPrivate(address)));
            Assert.All(options.Urls, url => Assert.DoesNotContain("0.0.0.0", url));

            Assert.True(BindPlan.TryResolve(null, out var detected, out _));
            Assert.Contains(IPAddress.Loopback, detected);
            Assert.All(detected, address => Assert.True(LanAddress.IsPrivate(address)));
            Assert.DoesNotContain(detected, address => address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }
}
