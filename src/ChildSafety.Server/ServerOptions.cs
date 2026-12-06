using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using ChildSafety;

namespace ChildSafety.Server;

public sealed class ServerOptions
{
    public const int DefaultPort = 8787;

    public required IReadOnlyList<IPAddress> Addresses { get; init; }
    public required int Port { get; init; }
    public required string Token { get; init; }
    public required string DataDirectory { get; init; }
    public bool TokenWasGenerated { get; init; }
    public bool PrintToken { get; init; }

    public IReadOnlyList<string> Urls => this.Addresses.Select(address => HttpUrl(address, this.Port)).ToArray();

    public static string Help =>
        """
        Child safety server

        Listens on this machine's LAN addresses and on localhost.
        It will not bind to a public address or to every interface.
        Do not forward the port to the internet.

          --bind <address>   LAN IP to listen on. Default: private addresses on this machine, plus localhost.
          --port <port>      Default: 8787
          --data <directory> Token and records. Default: ./data
          --token <token>    Use this token and store it in the data directory.
          --print-token      Print the token
          --help

        Environment: CHILD_SAFETY_BIND, CHILD_SAFETY_PORT, CHILD_SAFETY_DATA, CHILD_SAFETY_TOKEN

        Docker on the Ubuntu machine at home, from this repository:

          docker compose build
          docker compose up -d

        That uses the host network and does not publish a port. The token and records stay in the child-safety-data volume.
        """;

    public static bool TryLoad(string[] args, out ServerOptions? options, out string error, out bool help)
    {
        options = null;
        error = "";
        help = false;

        string? bind = Environment.GetEnvironmentVariable("CHILD_SAFETY_BIND");
        string? token = Environment.GetEnvironmentVariable("CHILD_SAFETY_TOKEN");
        var data = Environment.GetEnvironmentVariable("CHILD_SAFETY_DATA");
        var portText = Environment.GetEnvironmentVariable("CHILD_SAFETY_PORT");
        var printToken = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--help":
                case "-h":
                    help = true;
                    return false;
                case "--print-token":
                    printToken = true;
                    break;
                case "--bind":
                case "--port":
                case "--data":
                case "--token":
                    if (i + 1 >= args.Length)
                    {
                        error = "Missing a value after " + arg + ".";
                        return false;
                    }

                    var value = args[++i];
                    switch (arg)
                    {
                        case "--bind":
                            bind = value;
                            break;
                        case "--port":
                            portText = value;
                            break;
                        case "--data":
                            data = value;
                            break;
                        default:
                            token = value;
                            break;
                    }

                    break;
                default:
                    error = "Unknown argument " + arg + ".";
                    return false;
            }
        }

        var port = DefaultPort;
        if (!string.IsNullOrWhiteSpace(portText)
            && (!int.TryParse(portText, out port) || port is < 1 or > 65535))
        {
            error = "The port has to be between 1 and 65535.";
            return false;
        }

        if (!BindPlan.TryResolve(bind, out var addresses, out error))
            return false;

        data = string.IsNullOrWhiteSpace(data) ? Path.GetFullPath("data") : Path.GetFullPath(data);
        Directory.CreateDirectory(data);
        var tokenPath = Path.Combine(data, "server.json");
        var generated = false;
        if (string.IsNullOrWhiteSpace(token))
        {
            if (File.Exists(tokenPath) && TryReadToken(tokenPath, out var stored) && !string.IsNullOrWhiteSpace(stored))
            {
                token = stored;
            }
            else
            {
                token = GenerateToken();
                generated = true;
            }
        }

        WriteToken(tokenPath, token);
        options = new ServerOptions
        {
            Addresses = addresses,
            Port = port,
            Token = token,
            DataDirectory = data,
            TokenWasGenerated = generated,
            PrintToken = printToken,
        };
        return true;
    }

    public static string HttpUrl(IPAddress address, int port)
    {
        var host = address.AddressFamily == AddressFamily.InterNetworkV6 ? "[" + address + "]" : address.ToString();
        return "http://" + host + ":" + port + "/";
    }

    private static string GenerateToken()
    {
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static bool TryReadToken(string path, out string token)
    {
        token = "";
        try
        {
            var file = JsonSerializer.Deserialize<TokenFile>(File.ReadAllText(path), RecordJson.Options);
            token = file?.Token ?? "";
            return true;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void WriteToken(string path, string token)
    {
        var json = JsonSerializer.Serialize(new TokenFile { Token = token }, RecordJson.Options);
        File.WriteAllText(path, json + Environment.NewLine);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    private sealed class TokenFile
    {
        public string Token { get; set; } = "";
    }
}

public static class BindPlan
{
    public static bool TryResolve(string? bind, out IReadOnlyList<IPAddress> addresses, out string error)
    {
        addresses = [];
        error = "";
        if (string.IsNullOrWhiteSpace(bind))
        {
            addresses = Detect();
            return true;
        }

        if (!IPAddress.TryParse(bind.Trim(), out var address))
        {
            error = "Pass a LAN IP address, such as 192.168.1.20.";
            return false;
        }

        if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            error = "Refusing to listen on every interface. Pass this machine's LAN address.";
            return false;
        }

        if (!LanAddress.IsPrivate(address))
        {
            error = "Refusing to listen on that address. Pass this machine's LAN address, such as 192.168.1.20, or 127.0.0.1.";
            return false;
        }

        addresses = IPAddress.IsLoopback(address)
            ? [address]
            : [address, IPAddress.Loopback];
        return true;
    }

    private static IReadOnlyList<IPAddress> Detect()
    {
        var found = new List<IPAddress>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    if (IsUsefulLan(unicast.Address))
                        found.Add(unicast.Address);
                }
            }
        }
        catch (NetworkInformationException)
        {
        }

        found.Add(IPAddress.Loopback);
        return found.Distinct().ToArray();
    }

    private static bool IsUsefulLan(IPAddress address)
    {
        if (!LanAddress.IsPrivate(address) || IPAddress.IsLoopback(address))
            return false;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return !(bytes[0] == 169 && bytes[1] == 254);
        }

        var ipv6 = address.GetAddressBytes();
        return !(ipv6[0] == 0xFE && (ipv6[1] & 0xC0) == 0x80);
    }
}
