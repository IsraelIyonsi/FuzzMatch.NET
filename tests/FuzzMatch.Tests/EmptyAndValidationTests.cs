namespace FuzzMatch.Tests;

public sealed class EmptyAndValidationTests
{
    [Fact]
    public void Empty_string_semantics_are_pinned_to_rapidfuzz()
    {
        Assert.Equal(100.0, Fuzz.Ratio("", ""));
        Assert.Equal(100.0, Fuzz.PartialRatio("", ""));
        Assert.Equal(100.0, Fuzz.TokenSortRatio("", ""));
        Assert.Equal(0.0, Fuzz.TokenSetRatio("", ""));
        Assert.Equal(100.0, Fuzz.TokenRatio("", ""));
        Assert.Equal(100.0, Fuzz.PartialTokenSortRatio("", ""));
        Assert.Equal(0.0, Fuzz.PartialTokenSetRatio("", ""));
        Assert.Equal(100.0, Fuzz.PartialTokenRatio("", ""));
        Assert.Equal(0.0, Fuzz.WRatio("", ""));
        Assert.Equal(0.0, Fuzz.QRatio("", ""));
    }

    [Fact]
    public void One_sided_empty_scores_zero_everywhere()
    {
        foreach ((string s1, string s2) in new[] { ("a", ""), ("", "a") })
        {
            Assert.Equal(0.0, Fuzz.Ratio(s1, s2));
            Assert.Equal(0.0, Fuzz.PartialRatio(s1, s2));
            Assert.Equal(0.0, Fuzz.TokenSortRatio(s1, s2));
            Assert.Equal(0.0, Fuzz.TokenSetRatio(s1, s2));
            Assert.Equal(0.0, Fuzz.WRatio(s1, s2));
            Assert.Equal(0.0, Fuzz.QRatio(s1, s2));
        }
    }

    [Fact]
    public void Whitespace_only_inputs_behave_like_empty_after_default_processing()
    {
        Assert.Equal(100.0, Fuzz.Ratio("   ", " "));
        Assert.Equal(0.0, Fuzz.WRatio("   ", "abc"));
        Assert.Equal(0.0, Fuzz.QRatio("   ", "   "));
    }

    [Fact]
    public void Distance_empty_semantics()
    {
        Assert.Equal(0, Distance.Levenshtein("", ""));
        Assert.Equal(1.0, Distance.LevenshteinNormalizedSimilarity("", ""));
        Assert.Equal(0, Distance.Indel("", ""));
        Assert.Equal(1.0, Distance.IndelNormalizedSimilarity("", ""));
        Assert.Equal(1.0, Distance.JaroNormalizedSimilarity("", ""));
        Assert.Equal(0.0, Distance.JaroNormalizedSimilarity("", "abc"));
        Assert.Equal(0.0, Distance.JaroNormalizedSimilarity("abc", ""));
        Assert.Equal(1.0, Distance.JaroWinklerNormalizedSimilarity("", ""));
        Assert.Equal(0, Distance.Hamming("", ""));
        Assert.Equal(1.0, Distance.HammingNormalizedSimilarity("", ""));
        Assert.Equal(0, Distance.LcsSeqSimilarity("", ""));
        Assert.Equal(0, Distance.LcsSeq("", ""));
        Assert.Equal(1.0, Distance.LcsSeqNormalizedSimilarity("", ""));
        Assert.Equal(3, Distance.Levenshtein("", "abc"));
        Assert.Equal(3, Distance.Indel("abc", ""));
    }

    [Fact]
    public void Null_arguments_throw_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(static () => Fuzz.Ratio(null!, "a"));
        Assert.Throws<ArgumentNullException>(static () => Fuzz.Ratio("a", null!));
        Assert.Throws<ArgumentNullException>(static () => Fuzz.WRatio(null!, "a"));
        Assert.Throws<ArgumentNullException>(static () => Fuzz.Ratio("a", "b", null!, 0.0));
        Assert.Throws<ArgumentNullException>(static () => Distance.Levenshtein(null!, "a"));
        Assert.Throws<ArgumentNullException>(static () => Distance.JaroWinkler("a", null!));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Fuzz_scoreCutoff_outside_0_to_100_throws(double cutoff)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Fuzz.Ratio("a", "b", cutoff));
        Assert.Throws<ArgumentOutOfRangeException>(() => Fuzz.WRatio("a", "b", cutoff));
        Assert.Throws<ArgumentOutOfRangeException>(() => Fuzz.TokenSetRatio("a", "b", cutoff));
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Distance_normalized_cutoff_outside_0_to_1_throws(double cutoff)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Distance.LevenshteinNormalizedSimilarity("a", "b", cutoff));
        Assert.Throws<ArgumentOutOfRangeException>(() => Distance.JaroNormalizedSimilarity("a", "b", cutoff));
    }

    [Fact]
    public void Negative_integer_cutoff_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () => Distance.Levenshtein("a", "b", -1));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Distance.Indel("a", "b", -1));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Distance.LcsSeq("a", "b", -1));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Distance.Hamming("ab", "ab", -1));
    }

    [Fact]
    public void Hamming_length_mismatch_throws()
    {
        Assert.Throws<ArgumentException>(static () => Distance.Hamming("ab", "abc"));
        Assert.Throws<ArgumentException>(static () => Distance.HammingNormalizedSimilarity("ab", "abc"));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(0.26)]
    [InlineData(0.5)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void JaroWinkler_prefix_weight_outside_0_to_025_throws(double prefixWeight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Distance.JaroWinkler("a", "b", prefixWeight));
        Assert.Throws<ArgumentOutOfRangeException>(() => Distance.JaroWinklerNormalizedSimilarity("a", "b", prefixWeight));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    public void JaroWinkler_prefix_weight_within_0_to_025_is_accepted(double prefixWeight) =>
        Assert.InRange(Distance.JaroWinklerNormalizedSimilarity("MARTHA", "MARHTA", prefixWeight), 0.0, 1.0);

    [Fact]
    public void Custom_processor_is_applied()
    {
        static string Upper(string value) => value.ToUpperInvariant();
        var options = new FuzzOptions { Processor = Upper };
        Assert.Equal(100.0, Fuzz.Ratio("abc", "ABC", options));
    }

    [Fact]
    public void Processor_returning_null_throws()
    {
        var options = new FuzzOptions { Processor = static _ => null! };
        Assert.Throws<InvalidOperationException>(() => Fuzz.Ratio("a", "b", options));
    }

    [Fact]
    public void New_FuzzOptions_defaults_to_default_processing()
    {
        var options = new FuzzOptions();
        Assert.Equal(100.0, Fuzz.Ratio("Hello!", "hello", options));
    }

    [Fact]
    public void Raw_options_disable_processing()
    {
        Assert.Equal(100.0, Fuzz.Ratio("Hello!", "hello"));
        Assert.True(Fuzz.Ratio("Hello!", "hello", FuzzOptions.Raw) < 100.0);
    }

    [Fact]
    public void WRatio_branches_cover_all_length_ratio_regimes()
    {
        double similarLength = Fuzz.WRatio("new york mets", "new YORK mets");
        Assert.Equal(100.0, similarLength);

        double mediumRatio = Fuzz.WRatio("test", "testing testing one two three");
        Assert.True(mediumRatio > 0.0 && mediumRatio <= 90.0);

        string longHaystack = string.Join(' ', Enumerable.Repeat("padding words around the needle", 8)) + " target";
        double extremeRatio = Fuzz.WRatio("target", longHaystack);
        Assert.True(extremeRatio > 0.0 && extremeRatio <= 60.0);
    }
}
