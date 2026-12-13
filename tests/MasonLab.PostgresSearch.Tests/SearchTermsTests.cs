namespace MasonLab.PostgresSearch.Tests;

public class SearchTermsTests
{
    [Fact]
    public void The_text_is_trimmed_and_its_patterns_match_it_whole_as_a_prefix_and_anywhere()
    {
        var terms = new SearchTerms("  acme  ", 10);

        Assert.Equal("acme", terms.Text);
        Assert.Equal("acme", terms.Exact);
        Assert.Equal("acme%", terms.Prefix);
        Assert.Equal("%acme%", terms.Contains);
    }

    [Fact]
    public void Percent_underscore_and_the_escape_character_in_the_text_match_themselves()
    {
        var terms = new SearchTerms(@"50%_a\b", 10);

        Assert.Equal(@"50\%\_a\\b", terms.Exact);
        Assert.Equal(@"%50\%\_a\\b%", terms.Contains);
    }

    [Fact]
    public void The_words_query_holds_every_word_and_the_last_one_as_a_prefix_with_no_operator_from_the_text()
    {
        Assert.Equal("Muhammad & Kh:*", new SearchTerms("Muhammad Kh", 10).WordsQuery);
        Assert.Equal("a & b & c:*", new SearchTerms("a & b | !c:*", 10).WordsQuery);
        Assert.Equal("محمد:*", new SearchTerms("محمد", 10).WordsQuery);
        Assert.Null(new SearchTerms("--", 10).WordsQuery);
    }

    [Fact]
    public void The_text_is_folded_before_any_pattern_is_built()
    {
        var terms = new SearchTerms("علي كريم", 10);

        Assert.Equal("علي كريم", terms.Text);
        Assert.Equal("علی کریم", terms.Folded);
        Assert.Equal("علی & کریم:*", terms.WordsQuery);
        Assert.Equal("%علی کریم%", terms.Contains);
    }

    [Fact]
    public void Two_characters_are_short_and_three_are_not()
    {
        Assert.True(new SearchTerms("mu", 10).IsShort);
        Assert.False(new SearchTerms("muh", 10).IsShort);
        Assert.True(new SearchTerms("   ", 10).IsEmpty);
    }

    [Fact]
    public void The_typo_query_keeps_the_first_word_s_first_letters()
    {
        Assert.Equal("hus:*", new SearchTerms("hussian", 10).TypoQuery);
        Assert.Equal("sop:*", new SearchTerms("sopiha", 10).TypoQuery);
        Assert.Equal("jh:*", new SearchTerms("jhon smith", 10).TypoQuery);
        Assert.Null(new SearchTerms("mu", 10).TypoQuery);
    }

    [Fact]
    public void The_limit_is_at_least_one() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SearchTerms("x", 0));
}
