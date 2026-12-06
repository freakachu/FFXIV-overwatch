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
}
