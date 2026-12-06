namespace ChildSafety.Tests;

public class WordFilterTests
{
    private readonly WordFilter filter = WordFilter.Create(DefaultWordList.Words, DefaultWordList.Patterns);

    [Fact]
    public void Default_list_is_small_and_editable_input()
    {
        Assert.InRange(DefaultWordList.Words.Count, 15, 40);
        Assert.InRange(DefaultWordList.Patterns.Count, 4, 16);
        Assert.All(DefaultWordList.Patterns, pattern => Assert.InRange(pattern.Length, 1, WordFilter.MaxPatternLength));
    }

    [Theory]
    [InlineData("hello", false)]
    [InlineData("Fuck", true)]
    [InlineData("f.u.c.k", true)]
    [InlineData("f u c k", true)]
    [InlineData("peacock", false)]
    [InlineData("cockatrice", false)]
    [InlineData("document", false)]
    [InlineData("cucumber", false)]
    [InlineData("Middlesex", false)]
    [InlineData("unisex", false)]
    [InlineData("sexual", true)]
    [InlineData("OnlyFans", true)]
    [InlineData("firetruck", false)]
    [InlineData("function", false)]
    [InlineData("porcupine", false)]
    [InlineData("LGBTQIA+", true)]
    [InlineData("lgbtqia", true)]
    [InlineData("LGBTQ+", true)]
    [InlineData("2SLGBTQIA+", true)]
    [InlineData("LGBTQIAA", true)]
    [InlineData("LGBTQ2S+", true)]
    [InlineData("GLBTQ", true)]
    [InlineData("l.g.b.t.q", true)]
    [InlineData("l g b t q", true)]
    [InlineData("how old are you", true)]
    [InlineData("what's your age", true)]
    [InlineData("whats your age", true)]
    [InlineData("what is your age", true)]
    [InlineData("where do you live", true)]
    [InlineData("what's your name", true)]
    [InlineData("what is your name", true)]
    [InlineData("what grade are you in", true)]
    [InlineData("what grade are you", true)]
    [InlineData("ballot", false)]
    [InlineData("alibi", false)]
    [InlineData("a big table", false)]
    [InlineData("how old is that mount", false)]
    public void Default_words_match_whole_words_and_spaced_spellings(string text, bool match) =>
        Assert.Equal(match, this.filter.IsMatch(text));

    [Fact]
    public void Empty_list_matches_nothing()
    {
        var empty = WordFilter.Create([], []);
        Assert.False(empty.IsMatch("fuck"));
    }

    [Fact]
    public void Invalid_pattern_is_skipped()
    {
        var filter = WordFilter.Create(["zzz"], ["("]);
        Assert.NotEmpty(filter.PatternErrors);
        Assert.False(filter.IsMatch("hello"));
        Assert.True(filter.IsMatch("zzz"));
    }
}
