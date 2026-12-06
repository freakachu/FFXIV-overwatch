namespace ChildSafety.Tests;

public class WordFilterTests
{
    private readonly WordFilter filter = WordFilter.Create(DefaultWordList.Words, DefaultWordList.Patterns);

    [Fact]
    public void Default_list_is_small_and_editable_input()
    {
        Assert.InRange(DefaultWordList.Words.Count, 15, 40);
        Assert.InRange(DefaultWordList.Patterns.Count, 1, 8);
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
