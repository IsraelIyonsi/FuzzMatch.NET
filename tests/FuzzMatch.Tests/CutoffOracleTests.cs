namespace FuzzMatch.Tests;

public sealed class CutoffOracleTests
{
    public static TheoryData<int> FuzzIndices => OracleData.CutoffFuzzIndices;
    public static TheoryData<int> DistanceIndices => OracleData.CutoffDistanceIndices;

    [Theory]
    [MemberData(nameof(FuzzIndices))]
    public void Fuzz_scorers_with_cutoff_match_rapidfuzz(int index)
    {
        CutoffFuzzVector vector = OracleData.File.CutoffFuzz[index];
        double actual = Score(vector.Function, vector.S1, vector.S2, vector.Cutoff);
        Assert.True(
            Math.Abs(vector.Expected - actual) <= OracleData.ScoreTolerance,
            $"{vector.Function}(cutoff {vector.Cutoff}): expected {vector.Expected:R}, got {actual:R}");
    }

    [Theory]
    [MemberData(nameof(DistanceIndices))]
    public void Distance_metrics_with_cutoff_match_rapidfuzz(int index)
    {
        CutoffDistanceVector vector = OracleData.File.CutoffDistance[index];
        Assert.Equal(vector.Levenshtein, Distance.Levenshtein(vector.S1, vector.S2, vector.IntCutoff));
        Assert.Equal(
            vector.LevenshteinNormalizedSimilarity,
            Distance.LevenshteinNormalizedSimilarity(vector.S1, vector.S2, vector.NormCutoff),
            OracleData.ScoreTolerance);
        Assert.Equal(vector.Indel, Distance.Indel(vector.S1, vector.S2, vector.IntCutoff));
        Assert.Equal(
            vector.IndelNormalizedSimilarity,
            Distance.IndelNormalizedSimilarity(vector.S1, vector.S2, vector.NormCutoff),
            OracleData.ScoreTolerance);
        Assert.Equal(
            vector.JaroSimilarity,
            Distance.JaroNormalizedSimilarity(vector.S1, vector.S2, vector.NormCutoff),
            OracleData.ScoreTolerance);
        Assert.Equal(
            vector.JaroWinklerSimilarity,
            Distance.JaroWinklerNormalizedSimilarity(vector.S1, vector.S2, scoreCutoff: vector.NormCutoff),
            OracleData.ScoreTolerance);
        Assert.Equal(vector.LcsDistance, Distance.LcsSeq(vector.S1, vector.S2, vector.IntCutoff));
        Assert.Equal(vector.LcsSimilarity, Distance.LcsSeqSimilarity(vector.S1, vector.S2, vector.IntCutoff));
    }

    private static double Score(string function, string s1, string s2, double cutoff) => function switch
    {
        "ratio" => Fuzz.Ratio(s1, s2, cutoff),
        "partialRatio" => Fuzz.PartialRatio(s1, s2, cutoff),
        "tokenSortRatio" => Fuzz.TokenSortRatio(s1, s2, cutoff),
        "tokenSetRatio" => Fuzz.TokenSetRatio(s1, s2, cutoff),
        "tokenRatio" => Fuzz.TokenRatio(s1, s2, cutoff),
        "partialTokenSortRatio" => Fuzz.PartialTokenSortRatio(s1, s2, cutoff),
        "partialTokenSetRatio" => Fuzz.PartialTokenSetRatio(s1, s2, cutoff),
        "partialTokenRatio" => Fuzz.PartialTokenRatio(s1, s2, cutoff),
        "wRatio" => Fuzz.WRatio(s1, s2, cutoff),
        "qRatio" => Fuzz.QRatio(s1, s2, cutoff),
        _ => throw new ArgumentOutOfRangeException(nameof(function), function, "Unknown scorer."),
    };
}
