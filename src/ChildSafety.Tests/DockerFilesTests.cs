using ChildSafety.Server;
using Microsoft.Extensions.DependencyInjection;

namespace ChildSafety.Tests;

public class DockerFilesTests
{
    [Fact]
    public void Compose_does_not_publish_a_port_and_help_names_the_start_commands()
    {
        var root = RepoRoot();
        var compose = File.ReadAllText(Path.Combine(root, "docker-compose.yml"));
        Assert.Contains("network_mode: host", compose, StringComparison.Ordinal);
        Assert.Contains("child-safety-data:/data", compose, StringComparison.Ordinal);
        Assert.DoesNotContain("0.0.0.0", compose, StringComparison.Ordinal);
        Assert.DoesNotContain("ports:", compose, StringComparison.Ordinal);

        var dockerfile = File.ReadAllText(Path.Combine(root, "Dockerfile"));
        Assert.Contains("src/ChildSafety.Server", dockerfile, StringComparison.Ordinal);
        Assert.DoesNotContain("src/ChildSafety/", dockerfile, StringComparison.Ordinal);
        Assert.Contains("CHILD_SAFETY_DATA=/data", dockerfile, StringComparison.Ordinal);

        Assert.Contains("docker compose build", ServerOptions.Help, StringComparison.Ordinal);
        Assert.Contains("docker compose up -d", ServerOptions.Help, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Image_port_variable_does_not_open_every_interface()
    {
        var previousPorts = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS");
        var previousUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
        Environment.SetEnvironmentVariable("ASPNETCORE_HTTP_PORTS", "8080");
        Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://0.0.0.0:8080");
        var dir = Path.Combine(Path.GetTempPath(), "child-safety-docker-" + Guid.NewGuid().ToString("n"));
        var port = FreePort();
        var options = new ServerOptions
        {
            Addresses = [System.Net.IPAddress.Loopback],
            Port = port,
            Token = "home-token",
            DataDirectory = dir,
        };

        var app = ServerHost.Build(options);
        await app.StartAsync();
        try
        {
            var addresses = app.Services
                .GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
                .Features
                .Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()
                ?.Addresses;
            Assert.NotNull(addresses);
            var address = Assert.Single(addresses);
            Assert.Contains($"127.0.0.1:{port}", address, StringComparison.Ordinal);
            Assert.DoesNotContain("0.0.0.0", address, StringComparison.Ordinal);
            Assert.DoesNotContain(":8080", address, StringComparison.Ordinal);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
            Environment.SetEnvironmentVariable("ASPNETCORE_HTTP_PORTS", previousPorts);
            Environment.SetEnvironmentVariable("ASPNETCORE_URLS", previousUrls);
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "docker-compose.yml"))
                && File.Exists(Path.Combine(dir.FullName, "ChildSafety.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
