using System.Text.Json;
using System.Text.Json.Serialization;

namespace FuzzMatch.Tests;

public sealed class FuzzVector
{
    [JsonPropertyName("s1")] public required string S1 { get; init; }
    [JsonPropertyName("s2")] public required string S2 { get; init; }
    [JsonPropertyName("ratio")] public double Ratio { get; init; }
    [JsonPropertyName("partialRatio")] public double PartialRatio { get; init; }
    [JsonPropertyName("tokenSortRatio")] public double TokenSortRatio { get; init; }
    [JsonPropertyName("tokenSetRatio")] public double TokenSetRatio { get; init; }
    [JsonPropertyName("tokenRatio")] public double TokenRatio { get; init; }
    [JsonPropertyName("partialTokenSortRatio")] public double PartialTokenSortRatio { get; init; }
    [JsonPropertyName("partialTokenSetRatio")] public double PartialTokenSetRatio { get; init; }
    [JsonPropertyName("partialTokenRatio")] public double PartialTokenRatio { get; init; }
    [JsonPropertyName("wRatio")] public double WRatio { get; init; }
    [JsonPropertyName("qRatio")] public double QRatio { get; init; }
}

public sealed class DistanceVector
{
    [JsonPropertyName("s1")] public required string S1 { get; init; }
    [JsonPropertyName("s2")] public required string S2 { get; init; }
    [JsonPropertyName("lev")] public int Levenshtein { get; init; }
    [JsonPropertyName("levNormSim")] public double LevenshteinNormalizedSimilarity { get; init; }
    [JsonPropertyName("indel")] public int Indel { get; init; }
    [JsonPropertyName("indelNormSim")] public double IndelNormalizedSimilarity { get; init; }
    [JsonPropertyName("jaroSim")] public double JaroSimilarity { get; init; }
    [JsonPropertyName("jaroDist")] public double JaroDistance { get; init; }
    [JsonPropertyName("jwSim")] public double JaroWinklerSimilarity { get; init; }
    [JsonPropertyName("jwSimPw02")] public double JaroWinklerSimilarityPrefixWeight02 { get; init; }
    [JsonPropertyName("lcsSim")] public int LcsSimilarity { get; init; }
    [JsonPropertyName("lcsDist")] public int LcsDistance { get; init; }
    [JsonPropertyName("lcsNormSim")] public double LcsNormalizedSimilarity { get; init; }
    [JsonPropertyName("hamming")] public int? Hamming { get; init; }
    [JsonPropertyName("hammingNormSim")] public double? HammingNormalizedSimilarity { get; init; }
}

public sealed class CutoffFuzzVector
{
    [JsonPropertyName("s1")] public required string S1 { get; init; }
    [JsonPropertyName("s2")] public required string S2 { get; init; }
    [JsonPropertyName("fn")] public required string Function { get; init; }
    [JsonPropertyName("cutoff")] public double Cutoff { get; init; }
    [JsonPropertyName("expected")] public double Expected { get; init; }
}

public sealed class CutoffDistanceVector
{
    [JsonPropertyName("s1")] public required string S1 { get; init; }
    [JsonPropertyName("s2")] public required string S2 { get; init; }
    [JsonPropertyName("intCutoff")] public int IntCutoff { get; init; }
    [JsonPropertyName("normCutoff")] public double NormCutoff { get; init; }
    [JsonPropertyName("lev")] public int Levenshtein { get; init; }
    [JsonPropertyName("levNormSim")] public double LevenshteinNormalizedSimilarity { get; init; }
    [JsonPropertyName("indel")] public int Indel { get; init; }
    [JsonPropertyName("indelNormSim")] public double IndelNormalizedSimilarity { get; init; }
    [JsonPropertyName("jaroSim")] public double JaroSimilarity { get; init; }
    [JsonPropertyName("jwSim")] public double JaroWinklerSimilarity { get; init; }
    [JsonPropertyName("lcsDist")] public int LcsDistance { get; init; }
    [JsonPropertyName("lcsSim")] public int LcsSimilarity { get; init; }
}

public sealed class ProcessVector
{
    [JsonPropertyName("input")] public required string Input { get; init; }
    [JsonPropertyName("expected")] public required string Expected { get; init; }
}

public sealed class OracleFile
{
    [JsonPropertyName("rapidfuzzVersion")] public required string RapidfuzzVersion { get; init; }
    [JsonPropertyName("fuzzDefault")] public required List<FuzzVector> FuzzDefault { get; init; }
    [JsonPropertyName("fuzzRaw")] public required List<FuzzVector> FuzzRaw { get; init; }
    [JsonPropertyName("distance")] public required List<DistanceVector> Distance { get; init; }
    [JsonPropertyName("cutoffFuzz")] public required List<CutoffFuzzVector> CutoffFuzz { get; init; }
    [JsonPropertyName("cutoffDistance")] public required List<CutoffDistanceVector> CutoffDistance { get; init; }
    [JsonPropertyName("process")] public required List<ProcessVector> Process { get; init; }
}

public static class OracleData
{
    public const double ScoreTolerance = 1e-7;

    private static readonly Lazy<OracleFile> Instance = new(Load);

    public static OracleFile File => Instance.Value;

    public static TheoryData<int> FuzzDefaultIndices { get; } = Indices(File.FuzzDefault.Count);
    public static TheoryData<int> FuzzRawIndices { get; } = Indices(File.FuzzRaw.Count);
    public static TheoryData<int> DistanceIndices { get; } = Indices(File.Distance.Count);
    public static TheoryData<int> CutoffFuzzIndices { get; } = Indices(File.CutoffFuzz.Count);
    public static TheoryData<int> CutoffDistanceIndices { get; } = Indices(File.CutoffDistance.Count);
    public static TheoryData<int> ProcessIndices { get; } = Indices(File.Process.Count);

    private static OracleFile Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "TestData", "rapidfuzz_oracle.json");
        using FileStream stream = System.IO.File.OpenRead(path);
        return JsonSerializer.Deserialize<OracleFile>(stream)
            ?? throw new InvalidOperationException("Oracle file failed to deserialize.");
    }

    private static TheoryData<int> Indices(int count)
    {
        var data = new TheoryData<int>();
        for (int i = 0; i < count; i++)
        {
            data.Add(i);
        }

        return data;
    }
}
