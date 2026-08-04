using Xunit.Abstractions;

namespace FuzzMatch.Tests;

public sealed class BitParallelCrossCheckTests
{
    private const int RandomPairCount = 2500;
    private const int MaxLength = 200;
    private const int Seed = 987_654_321;

    private static readonly string[] Alphabets =
    [
        "ab",
        "abcd",
        "abcdefghij",
        "abcdefghijklmnopqrstuvwxyz",
        "abc def ",
        "абв xyz",
    ];

    private readonly ITestOutputHelper _output;

    public BitParallelCrossCheckTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Bit_parallel_Levenshtein_agrees_with_naive_dp_on_random_pairs()
    {
        var random = new Random(Seed);
        int smallPath = 0;
        int blockPath = 0;
        foreach ((string s1, string s2) in RandomPairs(random))
        {
            int expected = NaiveReference.Levenshtein(s1, s2);
            int actual = Distance.Levenshtein(s1, s2);
            Assert.True(
                expected == actual,
                $"Levenshtein mismatch for lengths {s1.Length}/{s2.Length}: naive {expected}, bit-parallel {actual} (s1=\"{s1}\", s2=\"{s2}\")");
            if (Math.Min(s1.Length, s2.Length) > 64)
            {
                blockPath++;
            }
            else
            {
                smallPath++;
            }
        }

        _output.WriteLine($"Levenshtein cross-check: {smallPath} single-word pairs, {blockPath} block pairs, all agree.");
        Assert.True(blockPath > 200, "The corpus must exercise the block variant.");
    }

    [Fact]
    public void Bit_parallel_Indel_agrees_with_naive_dp_on_random_pairs()
    {
        var random = new Random(Seed + 1);
        int checkedPairs = 0;
        foreach ((string s1, string s2) in RandomPairs(random))
        {
            int expected = NaiveReference.IndelDistance(s1, s2);
            int actual = Distance.Indel(s1, s2);
            Assert.True(
                expected == actual,
                $"Indel mismatch for lengths {s1.Length}/{s2.Length}: naive {expected}, bit-parallel {actual} (s1=\"{s1}\", s2=\"{s2}\")");
            checkedPairs++;
        }

        _output.WriteLine($"Indel cross-check: {checkedPairs} pairs agree.");
    }

    [Fact]
    public void Bit_parallel_Lcs_agrees_with_naive_dp_on_random_pairs()
    {
        var random = new Random(Seed + 2);
        foreach ((string s1, string s2) in RandomPairs(random))
        {
            int expected = NaiveReference.LcsLength(s1, s2);
            int actual = Distance.LcsSeqSimilarity(s1, s2);
            Assert.True(
                expected == actual,
                $"LCS mismatch for lengths {s1.Length}/{s2.Length}: naive {expected}, bit-parallel {actual} (s1=\"{s1}\", s2=\"{s2}\")");
        }
    }

    [Fact]
    public void Bit_parallel_Levenshtein_with_cutoff_agrees_with_filtered_naive_dp()
    {
        var random = new Random(Seed + 3);
        foreach ((string s1, string s2) in RandomPairs(random))
        {
            int cutoff = random.Next(0, MaxLength);
            int naive = NaiveReference.Levenshtein(s1, s2);
            int expected = naive <= cutoff ? naive : cutoff + 1;
            int actual = Distance.Levenshtein(s1, s2, cutoff);
            Assert.True(
                expected == actual,
                $"Levenshtein cutoff mismatch (cutoff {cutoff}, lengths {s1.Length}/{s2.Length}): expected {expected}, got {actual}");
        }
    }

    [Fact]
    public void Word_boundary_lengths_are_exact()
    {
        var random = new Random(Seed + 4);
        int[] lengths = [0, 1, 2, 63, 64, 65, 127, 128, 129, 191, 192, 193];
        foreach (int length1 in lengths)
        {
            foreach (int length2 in lengths)
            {
                string s1 = NaiveReference.RandomString(random, "abc", length1);
                string s2 = NaiveReference.RandomString(random, "abc", length2);
                Assert.Equal(NaiveReference.Levenshtein(s1, s2), Distance.Levenshtein(s1, s2));
                Assert.Equal(NaiveReference.IndelDistance(s1, s2), Distance.Indel(s1, s2));
                Assert.Equal(NaiveReference.LcsLength(s1, s2), Distance.LcsSeqSimilarity(s1, s2));
            }
        }
    }

    [Fact]
    public void Partial_ratio_agrees_with_exhaustive_window_scan()
    {
        var random = new Random(Seed + 5);
        int checkedPairs = 0;
        for (int i = 0; i < 400; i++)
        {
            string alphabet = Alphabets[random.Next(Alphabets.Length)];
            int needleLength = random.Next(0, 120);
            int haystackLength = needleLength + random.Next(0, 120);
            string needle = NaiveReference.RandomString(random, alphabet, needleLength);
            string haystack = NaiveReference.RandomString(random, alphabet, haystackLength);

            double expected = ExhaustivePartialRatio(needle, haystack);
            double actual = Fuzz.PartialRatio(needle, haystack, FuzzOptions.Raw);
            Assert.True(
                Math.Abs(expected - actual) <= OracleData.ScoreTolerance,
                $"PartialRatio mismatch for lengths {needleLength}/{haystackLength}: exhaustive {expected:R}, implementation {actual:R}");
            checkedPairs++;
        }

        _output.WriteLine($"PartialRatio cross-check: {checkedPairs} pairs agree with the exhaustive scan.");
    }

    private static double ExhaustivePartialRatio(string s1, string s2)
    {
        if (s1.Length == 0 && s2.Length == 0)
        {
            return 100.0;
        }

        (string shorter, string longer) = s1.Length <= s2.Length ? (s1, s2) : (s2, s1);
        double best = BestOverWindows(shorter, longer);
        if (best != 100.0 && s1.Length == s2.Length)
        {
            best = Math.Max(best, BestOverWindows(longer, shorter));
        }

        return best;
    }

    private static double BestOverWindows(string needle, string haystack)
    {
        if (needle.Length == 0)
        {
            return 0.0;
        }

        double best = 0.0;
        for (int i = 1; i < needle.Length; i++)
        {
            best = Math.Max(best, NaiveReference.IndelNormalizedSimilarity(needle, haystack[..Math.Min(i, haystack.Length)]));
        }

        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            best = Math.Max(best, NaiveReference.IndelNormalizedSimilarity(needle, haystack.Substring(i, needle.Length)));
        }

        for (int i = Math.Max(0, haystack.Length - needle.Length); i < haystack.Length; i++)
        {
            best = Math.Max(best, NaiveReference.IndelNormalizedSimilarity(needle, haystack[i..]));
        }

        return best * 100.0;
    }

    private static IEnumerable<(string, string)> RandomPairs(Random random)
    {
        for (int i = 0; i < RandomPairCount; i++)
        {
            string alphabet = Alphabets[random.Next(Alphabets.Length)];
            int length1 = random.Next(0, MaxLength + 1);
            int length2 = random.Next(0, MaxLength + 1);
            yield return (
                NaiveReference.RandomString(random, alphabet, length1),
                NaiveReference.RandomString(random, alphabet, length2));
        }

        for (int i = 0; i < 300; i++)
        {
            int length1 = random.Next(60, 70);
            int length2 = random.Next(60, 70);
            yield return (
                NaiveReference.RandomString(random, "ab", length1),
                NaiveReference.RandomString(random, "ab", length2));
        }

        for (int i = 0; i < 200; i++)
        {
            int length1 = random.Next(120, MaxLength + 1);
            int length2 = random.Next(120, MaxLength + 1);
            yield return (
                NaiveReference.RandomString(random, "abcd", length1),
                NaiveReference.RandomString(random, "abcd", length2));
        }
    }
}
