namespace FuzzMatch.Tests;

public sealed class ProcessDefaultTests
{
    public static TheoryData<int> Indices => OracleData.ProcessIndices;

    [Theory]
    [MemberData(nameof(Indices))]
    public void Default_processing_matches_rapidfuzz(int index)
    {
        ProcessVector vector = OracleData.File.Process[index];
        Assert.Equal(vector.Expected, Process.Default(vector.Input));
    }

    [Theory]
    [InlineData("Hello, World!", "hello  world")]
    [InlineData("  spaced  ", "spaced")]
    [InlineData("UPPER lower 42", "upper lower 42")]
    [InlineData("dash-separated-words", "dash separated words")]
    [InlineData("tabs\tstay\tinterior", "tabs stay interior")]
    [InlineData("", "")]
    [InlineData("!@#$%", "")]
    [InlineData("a", "a")]
    public void Curated_processing_table(string input, string expected) =>
        Assert.Equal(expected, Process.Default(input));

    [Fact]
    public void Already_processed_input_returns_the_same_instance()
    {
        const string processed = "hello world 42";
        Assert.Same(processed, Process.Default(processed));
    }

    [Fact]
    public void Interior_whitespace_is_preserved_not_collapsed() =>
        Assert.Equal("a  b", Process.Default("a--b"));

    [Fact]
    public void Underscore_is_treated_as_a_separator() =>
        Assert.Equal("a b c", Process.Default("a_b_c"));

    [Fact]
    public void Null_input_throws() =>
        Assert.Throws<ArgumentNullException>(static () => Process.Default(null!));
}
