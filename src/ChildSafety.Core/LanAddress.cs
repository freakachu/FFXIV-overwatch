using System.Net;
using System.Net.Sockets;

namespace ChildSafety;

public readonly record struct UrlDecision(bool AllowSave, bool AllowUpload, string Message);

/// <summary>
/// The home server and the plugin upload target stay on loopback or a private LAN address.
/// </summary>
public static class LanAddress
{
    public static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address))
            return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            if (bytes[0] == 10)
                return true;
            if (bytes[0] == 192 && bytes[1] == 168)
                return true;
            if (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
                return true;
            if (bytes[0] == 169 && bytes[1] == 254)
                return true;
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();
            if ((bytes[0] & 0xFE) == 0xFC)
                return true;
            if (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80)
                return true;
        }

        return false;
    }

    public static UrlDecision Inspect(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return new UrlDecision(true, false, "");

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return new UrlDecision(false, false, "Enter a full address, such as http://192.168.1.20:8787.");

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return new UrlDecision(false, false, "The address has to be http or https.");

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return new UrlDecision(false, false, "Don't put a username or password in the address.");

        if (IPAddress.TryParse(uri.IdnHost, out var ip))
        {
            if (!IsPrivate(ip))
                return new UrlDecision(false, false, "That address is not on a home network. Use the server's LAN address.");

            return new UrlDecision(true, true, "");
        }

        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return new UrlDecision(true, true, "");

        try
        {
            var addresses = Dns.GetHostAddresses(uri.IdnHost);
            if (addresses.Length == 0)
                return new UrlDecision(true, false, "That name did not resolve. Uploads wait until it points at a LAN address.");

            if (addresses.Any(candidate => !IsPrivate(candidate)))
                return new UrlDecision(false, false, "That name points at the public internet. Use a LAN address.");

            return new UrlDecision(true, true, "");
        }
        catch (SocketException)
        {
            return new UrlDecision(true, false, "That name did not resolve. Uploads wait until it points at a LAN address.");
        }
    }

    public static bool TryUploadOrigin(string? url, out Uri? origin)
    {
        origin = null;
        var decision = Inspect(url);
        if (!decision.AllowUpload || !Uri.TryCreate(url!.Trim(), UriKind.Absolute, out var uri))
            return false;

        if (!Uri.TryCreate(uri.Scheme + "://" + uri.Authority, UriKind.Absolute, out var root))
            return false;

        origin = root;
        return true;
    }
}
