namespace ChildSafety;

/// <summary>
/// Channel names are <c>XivChatType</c> names. Party finder is not a chat channel.
/// </summary>
public static class Channels
{
    public const string Say = "Say";
    public const string Shout = "Shout";
    public const string Yell = "Yell";
    public const string TellOutgoing = "TellOutgoing";
    public const string TellIncoming = "TellIncoming";
    public const string Party = "Party";
    public const string CrossParty = "CrossParty";
    public const string Alliance = "Alliance";
    public const string NoviceNetwork = "NoviceNetwork";
    public const string FreeCompany = "FreeCompany";
    public const string FreeCompanyAnnouncement = "FreeCompanyAnnouncement";
    public const string FreeCompanyLoginLogout = "FreeCompanyLoginLogout";

    private static readonly HashSet<string> Filtered = BuildFiltered();
    private static readonly HashSet<string> Flagged = BuildFlagged();
    private static readonly HashSet<string> LoggedFreeCompany = new(StringComparer.Ordinal)
    {
        FreeCompany,
        FreeCompanyAnnouncement,
    };

    private static readonly HashSet<string> AlwaysLoggedIncoming = new(StringComparer.Ordinal)
    {
        TellIncoming,
        Party,
        CrossParty,
    };

    public static IReadOnlyList<string> FlagChannels { get; } = Flagged.OrderBy(name => name, StringComparer.Ordinal).ToArray();

    public static bool IsFiltered(string? channel) => channel is not null && Filtered.Contains(channel);

    public static bool IsFlagChannel(string? channel) => channel is not null && Flagged.Contains(channel);

    public static bool IsLoggedFreeCompany(string? channel) => channel is not null && LoggedFreeCompany.Contains(channel);

    public static bool IsAlwaysLoggedIncoming(string? channel) => channel is not null && AlwaysLoggedIncoming.Contains(channel);

    public static bool IsDashboardFlag(string? channel, bool hidden) => hidden && IsFlagChannel(channel);

    /// <summary>
    /// Default log-window color for a stored channel, as RGB hex.
    /// Values are the <c>XivChatTypeInfo</c> defaults in current Dalamud
    /// (<c>0xAARRGGBB</c> with the alpha dropped). Tell outgoing uses the tell
    /// color. Free Company announcements use the Free Company color. Sign has
    /// no published default, so it uses the dashboard paper color.
    /// </summary>
    public static string Background(string? channel)
    {
        if (string.IsNullOrEmpty(channel))
            return Paper;

        if (channel.Length == 3
            && channel.StartsWith("Ls", StringComparison.Ordinal)
            && channel[2] is >= '1' and <= '8')
            return Linkshell;

        const string cross = "CrossLinkShell";
        if (channel.StartsWith(cross, StringComparison.Ordinal)
            && int.TryParse(channel.AsSpan(cross.Length), out var linkshell)
            && linkshell is >= 1 and <= 8)
            return CrossLinkshell;

        return channel switch
        {
            Say => "#ffffff",
            Shout => "#ff4500",
            Yell => "#ffff00",
            TellOutgoing or TellIncoming => "#ff69b4",
            Party or CrossParty => "#1e90ff",
            Alliance => "#ff4500",
            NoviceNetwork or "CustomEmote" or "StandardEmote" => "#8b4513",
            FreeCompany or FreeCompanyAnnouncement or FreeCompanyLoginLogout => "#00bfff",
            "PvPTeam" => "#f4a460",
            _ => Paper,
        };
    }

    /// <summary>
    /// Black or white text, whichever contrasts more with <see cref="Background"/>.
    /// </summary>
    public static string Ink(string? channel) => PreferDarkText(Background(channel)) ? InkDark : InkLight;

    public const string Paper = "#f7f3eb";
    public const string InkDark = "#1d1a16";
    public const string InkLight = "#ffffff";
    public const string FlagBorder = "#c62828";

    private const string Linkshell = "#228b22";
    private const string CrossLinkshell = "#1e90ff";

    public static string Display(string? channel)
    {
        if (string.IsNullOrEmpty(channel))
            return "";

        if (channel.Length == 3 && channel.StartsWith("Ls", StringComparison.Ordinal) && char.IsDigit(channel[2]))
            return "Linkshell " + channel[2];

        const string cross = "CrossLinkShell";
        if (channel.StartsWith(cross, StringComparison.Ordinal)
            && int.TryParse(channel.AsSpan(cross.Length), out var linkshell))
            return "Cross-world linkshell " + linkshell;

        return channel switch
        {
            Say => "Say",
            Shout => "Shout",
            Yell => "Yell",
            TellIncoming => "Tell (incoming)",
            TellOutgoing => "Tell (outgoing)",
            Party => "Party",
            CrossParty => "Party (cross-world)",
            Alliance => "Alliance",
            NoviceNetwork => "Novice Network",
            FreeCompany => "Free Company",
            FreeCompanyAnnouncement => "Free Company announcement",
            FreeCompanyLoginLogout => "Free Company login",
            "CustomEmote" => "Custom emote",
            "StandardEmote" => "Emote",
            "PvPTeam" => "PvP team",
            "Sign" => "Sign",
            _ => channel,
        };
    }

    private static HashSet<string> BuildFiltered()
    {
        var set = new HashSet<string>(StringComparer.Ordinal)
        {
            Say,
            Shout,
            Yell,
            TellOutgoing,
            TellIncoming,
            Party,
            CrossParty,
            Alliance,
            NoviceNetwork,
            "CustomEmote",
            "StandardEmote",
            "PvPTeam",
            "Sign",
        };
        AddLinkshells(set);
        return set;
    }

    private static HashSet<string> BuildFlagged()
    {
        var set = new HashSet<string>(StringComparer.Ordinal)
        {
            Say,
            TellOutgoing,
            TellIncoming,
            Party,
            CrossParty,
        };
        AddLinkshells(set);
        return set;
    }

    private static void AddLinkshells(HashSet<string> set)
    {
        for (var i = 1; i <= 8; i++)
        {
            set.Add("Ls" + i);
            set.Add("CrossLinkShell" + i);
        }
    }

    private static bool PreferDarkText(string hex)
    {
        var luminance = (0.2126 * Linear(hex, 1)) + (0.7152 * Linear(hex, 3)) + (0.0722 * Linear(hex, 5));
        var white = 1.05 / (luminance + 0.05);
        var black = (luminance + 0.05) / 0.05;
        return black >= white;
    }

    private static double Linear(string hex, int start)
    {
        var s = Convert.ToInt32(hex.Substring(start, 2), 16) / 255d;
        return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
