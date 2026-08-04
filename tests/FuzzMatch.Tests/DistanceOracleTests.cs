namespace FuzzMatch.Tests;

public sealed class DistanceOracleTests
{
    private const double PrefixWeight02 = 0.2;

    public static TheoryData<int> Indices => OracleData.DistanceIndices;

    [Theory]
    [MemberData(nameof(Indices))]
    public void Levenshtein_matches_rapidfuzz(int index)
    {
        DistanceVector vector = OracleData.File.Distance[index];
        Assert.Equal(vector.Levenshtein, Distance.Levenshtein(vector.S1, vector.S2));
        Assert.Equal(
            vector.LevenshteinNormalizedSimilarity,
            Distance.LevenshteinNormalizedSimilarity(vector.S1, vector.S2),
            OracleData.ScoreTolerance);
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void Indel_matches_rapidfuzz(int index)
    {
        DistanceVector vector = OracleData.File.Distance[index];
        Assert.Equal(vector.Indel, Distance.Indel(vector.S1, vector.S2));
        Assert.Equal(
            vector.IndelNormalizedSimilarity,
            Distance.IndelNormalizedSimilarity(vector.S1, vector.S2),
            OracleData.ScoreTolerance);
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void Jaro_matches_rapidfuzz(int index)
    {
        DistanceVector vector = OracleData.File.Distance[index];
        Assert.Equal(
            vector.JaroSimilarity,
            Distance.JaroNormalizedSimilarity(vector.S1, vector.S2),
            OracleData.ScoreTolerance);
        Assert.Equal(vector.JaroDistance, Distance.Jaro(vector.S1, vector.S2), OracleData.ScoreTolerance);
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void JaroWinkler_matches_rapidfuzz(int index)
    {
        DistanceVector vector = OracleData.File.Distance[index];
        Assert.Equal(
            vector.JaroWinklerSimilarity,
            Distance.JaroWinklerNormalizedSimilarity(vector.S1, vector.S2),
            OracleData.ScoreTolerance);
        Assert.Equal(
            vector.JaroWinklerSimilarityPrefixWeight02,
            Distance.JaroWinklerNormalizedSimilarity(vector.S1, vector.S2, PrefixWeight02),
            OracleData.ScoreTolerance);
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void LcsSeq_matches_rapidfuzz(int index)
    {
        DistanceVector vector = OracleData.File.Distance[index];
        Assert.Equal(vector.LcsSimilarity, Distance.LcsSeqSimilarity(vector.S1, vector.S2));
        Assert.Equal(vector.LcsDistance, Distance.LcsSeq(vector.S1, vector.S2));
        Assert.Equal(
            vector.LcsNormalizedSimilarity,
            Distance.LcsSeqNormalizedSimilarity(vector.S1, vector.S2),
            OracleData.ScoreTolerance);
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void Hamming_matches_rapidfuzz_for_equal_lengths(int index)
    {
        DistanceVector vector = OracleData.File.Distance[index];
        if (vector.Hamming is null)
        {
            return;
        }

        Assert.Equal(vector.Hamming.Value, Distance.Hamming(vector.S1, vector.S2));
        Assert.Equal(
            vector.HammingNormalizedSimilarity!.Value,
            Distance.HammingNormalizedSimilarity(vector.S1, vector.S2),
            OracleData.ScoreTolerance);
    }
}
