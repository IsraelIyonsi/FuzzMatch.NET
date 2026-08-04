namespace FuzzMatch.Tests;

public sealed class FuzzOracleTests
{
    public static TheoryData<int> DefaultIndices => OracleData.FuzzDefaultIndices;
    public static TheoryData<int> RawIndices => OracleData.FuzzRawIndices;

    [Theory]
    [MemberData(nameof(DefaultIndices))]
    public void Default_processing_matches_rapidfuzz(int index)
    {
        FuzzVector vector = OracleData.File.FuzzDefault[index];
        AssertVector(vector, FuzzOptions.Default);
    }

    [Theory]
    [MemberData(nameof(RawIndices))]
    public void Raw_processing_matches_rapidfuzz(int index)
    {
        FuzzVector vector = OracleData.File.FuzzRaw[index];
        AssertVector(vector, FuzzOptions.Raw);
    }

    private static void AssertVector(FuzzVector vector, FuzzOptions options)
    {
        AssertScore(vector, "ratio", vector.Ratio, Fuzz.Ratio(vector.S1, vector.S2, options));
        AssertScore(vector, "partialRatio", vector.PartialRatio, Fuzz.PartialRatio(vector.S1, vector.S2, options));
        AssertScore(vector, "tokenSortRatio", vector.TokenSortRatio, Fuzz.TokenSortRatio(vector.S1, vector.S2, options));
        AssertScore(vector, "tokenSetRatio", vector.TokenSetRatio, Fuzz.TokenSetRatio(vector.S1, vector.S2, options));
        AssertScore(vector, "tokenRatio", vector.TokenRatio, Fuzz.TokenRatio(vector.S1, vector.S2, options));
        AssertScore(
            vector, "partialTokenSortRatio", vector.PartialTokenSortRatio,
            Fuzz.PartialTokenSortRatio(vector.S1, vector.S2, options));
        AssertScore(
            vector, "partialTokenSetRatio", vector.PartialTokenSetRatio,
            Fuzz.PartialTokenSetRatio(vector.S1, vector.S2, options));
        AssertScore(
            vector, "partialTokenRatio", vector.PartialTokenRatio,
            Fuzz.PartialTokenRatio(vector.S1, vector.S2, options));
        AssertScore(vector, "wRatio", vector.WRatio, Fuzz.WRatio(vector.S1, vector.S2, options));
        AssertScore(vector, "qRatio", vector.QRatio, Fuzz.QRatio(vector.S1, vector.S2, options));
    }

    private static void AssertScore(FuzzVector vector, string function, double expected, double actual)
    {
        Assert.True(
            Math.Abs(expected - actual) <= OracleData.ScoreTolerance,
            $"{function}({Show(vector.S1)}, {Show(vector.S2)}): expected {expected:R}, got {actual:R}");
    }

    private static string Show(string value) =>
        value.Length <= 40 ? $"\"{value}\"" : $"\"{value[..37]}...\" (length {value.Length})";
}
