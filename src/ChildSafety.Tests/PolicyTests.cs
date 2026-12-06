namespace ChildSafety.Tests;

public class PolicyTests
{
    [Theory]
    [MemberData(nameof(Decisions))]
    public void Chat_rules(string channel, string sender, bool matched, bool hide, bool record, string direction)
    {
        var decision = ChatLogPolicy.Decide(channel, sender, "Kid Name", matched);
        Assert.Equal(hide, decision.Hide);
        Assert.Equal(record, decision.Record);
        Assert.Equal(direction, decision.Direction);
    }

    [Theory]
    [InlineData("Say", true)]
    [InlineData("TellIncoming", true)]
    [InlineData("TellOutgoing", true)]
    [InlineData("Party", true)]
    [InlineData("CrossParty", true)]
    [InlineData("Ls1", true)]
    [InlineData("Ls8", true)]
    [InlineData("CrossLinkShell1", true)]
    [InlineData("CrossLinkShell8", true)]
    [InlineData("Shout", false)]
    [InlineData("Yell", false)]
    [InlineData("Alliance", false)]
    [InlineData("NoviceNetwork", false)]
    [InlineData("FreeCompany", false)]
    [InlineData("PartyFinder", false)]
    public void Dashboard_flag_is_only_for_hidden_private_channels(string channel, bool flagged)
    {
        Assert.Equal(flagged, Channels.IsDashboardFlag(channel, hidden: true));
        Assert.False(Channels.IsDashboardFlag(channel, hidden: false));
    }

    [Fact]
    public void Sender_match_allows_a_world_suffix_and_rejects_a_longer_name()
    {
        Assert.True(ChatLogPolicy.SenderIsChild("Kid Name", "Kid Name"));
        Assert.True(ChatLogPolicy.SenderIsChild("Kid Name@Lamia", "Kid Name"));
        Assert.True(ChatLogPolicy.SenderIsChild("Kid Name Lamia", "Kid Name"));
        Assert.False(ChatLogPolicy.SenderIsChild("Kid Nameson", "Kid Name"));
        Assert.False(ChatLogPolicy.SenderIsChild("Other", "Kid Name"));
        Assert.False(ChatLogPolicy.SenderIsChild("", "Kid Name"));
    }

    [Fact]
    public void Gil_is_currency_item_1() => Assert.Equal(1u, Gil.ItemId);

    public static IEnumerable<object[]> Decisions()
    {
        const string sent = ChatDirection.Sent;
        const string received = ChatDirection.Received;
        yield return Row("Say", "Other", true, true, true, received);
        yield return Row("Say", "Other", false, false, false, received);
        yield return Row("Say", "Kid Name", true, true, true, sent);
        yield return Row("Say", "Kid Name@Lamia", false, false, true, sent);
        yield return Row("Say", "Kid Nameson", false, false, false, received);
        yield return Row("Shout", "Kid Name", true, true, true, sent);
        yield return Row("Shout", "Other", true, true, false, received);
        yield return Row("Yell", "Other", true, true, false, received);
        yield return Row("Alliance", "Other", true, true, false, received);
        yield return Row("NoviceNetwork", "Other", true, true, false, received);
        yield return Row("Party", "Other", false, false, true, received);
        yield return Row("Party", "Kid Name", true, true, true, sent);
        yield return Row("CrossParty", "Other", true, true, true, received);
        yield return Row("TellIncoming", "Other", true, true, true, received);
        yield return Row("TellIncoming", "Other", false, false, true, received);
        yield return Row("TellOutgoing", "Other Person", true, true, true, sent);
        yield return Row("FreeCompany", "Kid Name", true, false, true, sent);
        yield return Row("FreeCompany", "Other", true, false, false, received);
        yield return Row("FreeCompanyAnnouncement", "Kid Name", false, false, true, sent);
        yield return Row("FreeCompanyLoginLogout", "Kid Name", true, false, false, sent);
        yield return Row("Ls1", "Other", true, true, true, received);
        yield return Row("Ls3", "Other", false, false, false, received);
        yield return Row("CrossLinkShell2", "Other", true, true, true, received);
        yield return Row("CustomEmote", "Other", true, true, false, received);
        yield return Row("CustomEmote", "Kid Name", true, true, true, sent);
        yield return Row("Damage", "Kid Name", true, false, false, sent);
        yield return Row("Notice", "Other", true, false, false, received);
        yield return Row("SystemMessage", "Other", true, false, false, received);
        yield return Row("NPCDialogue", "Other", true, false, false, received);
        yield return Row("GmTell", "Other", true, false, false, received);
        yield return Row("Echo", "Kid Name", true, false, false, sent);
        yield return Row("Sign", "Other", true, true, false, received);
        yield return Row("PvPTeam", "Kid Name", false, false, true, sent);
    }

    private static object[] Row(string channel, string sender, bool matched, bool hide, bool record, string direction) =>
        [channel, sender, matched, hide, record, direction];
}
