namespace ChildSafety;

public static class ChatDirection
{
    public const string Sent = "sent";
    public const string Received = "received";
}

public readonly record struct ChatDecision(bool Hide, bool Record, string Direction);

/// <summary>
/// Hide a match on player chat other than free company. Record what the child sends,
/// incoming tells, party chat, and a hidden say or linkshell line.
/// </summary>
public static class ChatLogPolicy
{
    public static bool SenderIsChild(string? sender, string? characterName)
    {
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(characterName))
            return false;

        var name = characterName.Trim();
        var text = sender.Trim();
        if (text.Equals(name, StringComparison.Ordinal))
            return true;

        if (!text.StartsWith(name, StringComparison.Ordinal))
            return false;

        return !char.IsLetterOrDigit(text[name.Length]);
    }

    public static ChatDecision Decide(string? channel, string? sender, string? characterName, bool matched)
    {
        var name = channel ?? "";
        var sent = name == Channels.TellOutgoing || SenderIsChild(sender, characterName);
        var hide = matched && Channels.IsFiltered(name);
        var record =
            (sent && (Channels.IsFiltered(name) || Channels.IsLoggedFreeCompany(name)))
            || Channels.IsAlwaysLoggedIncoming(name)
            || (hide && Channels.IsFlagChannel(name));

        return new ChatDecision(hide, record, sent ? ChatDirection.Sent : ChatDirection.Received);
    }
}
