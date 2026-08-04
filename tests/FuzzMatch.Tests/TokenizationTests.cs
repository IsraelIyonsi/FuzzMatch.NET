namespace FuzzMatch.Tests;

public sealed class TokenizationTests
{
    public static TheoryData<char> SeparatorCodePoints { get; } = new()
    {
        '\u0009', '\u000A', '\u000B', '\u000C', '\u000D', '\u001C',
        '\u001D', '\u001E', '\u001F', '\u0020', '\u1680', '\u2000',
        '\u2001', '\u2002', '\u2003', '\u2004', '\u2005', '\u2006',
        '\u2007', '\u2008', '\u2009', '\u200A', '\u2028', '\u2029',
        '\u202F', '\u205F', '\u3000',
    };

    public static TheoryData<char> NonSeparatorCodePoints { get; } = new()
    {
        '\u0085', '\u00A0', '\u200B',
    };

    [Theory]
    [MemberData(nameof(SeparatorCodePoints))]
    public void Raw_tokenization_splits_on_rapidfuzz_separator_table(char separator) =>
        Assert.Equal(
            100.0,
            Fuzz.TokenSortRatio($"foo{separator}bar", $"bar{separator}foo", FuzzOptions.Raw));

    [Theory]
    [MemberData(nameof(NonSeparatorCodePoints))]
    public void Raw_tokenization_does_not_split_on_non_separator_whitespace(char nonSeparator)
    {
        double score = Fuzz.TokenSortRatio($"foo{nonSeparator}bar", $"bar{nonSeparator}foo", FuzzOptions.Raw);
        Assert.True(score < 100.0, $"U+{(int)nonSeparator:X4} must not split tokens in raw mode, got {score}");
    }

    [Fact]
    public void Processed_mode_still_splits_on_all_whitespace_because_preprocessing_folds_it()
    {
        Assert.Equal(100.0, Fuzz.TokenSortRatio("foo\u00A0bar", "bar\u00A0foo"));
        Assert.Equal(100.0, Fuzz.TokenSortRatio("foo\u0085bar", "bar\u0085foo"));
    }
}
