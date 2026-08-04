using System.Diagnostics;
using Xunit.Abstractions;

namespace FuzzMatch.Tests;

public sealed class PerformanceTests
{
    private const int WarmupIterations = 20_000;
    private const int ThroughputIterations = 200_000;
    private const double MinimumComparisonsPerSecond = 200_000;
    private const int LinearityRepeats = 3;
    private const double MaxLinearityRatio = 6.0;
    private const int ZeroAllocationWarmup = 2_000;
    private const int ZeroAllocationIterations = 1_000;

    private static readonly (string, string)[] MixedCorpus =
    [
        ("this is a test", "this is a test"),
        ("new york mets", "new york jets"),
        ("chidi okonkwo", "okonkwo chidi"),
        ("payment reference 2291", "payment reference 2921"),
        ("acme corporation", "acme corp"),
        ("lorem ipsum dolor sit amet", "lorem ipsum dolor sit arnet"),
        ("short", "a noticeably longer string value"),
        ("dedup me", "dedup me please"),
    ];

    private readonly ITestOutputHelper _output;

    public PerformanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Ratio_throughput_on_mixed_corpus_meets_floor()
    {
        for (int i = 0; i < WarmupIterations; i++)
        {
            (string s1, string s2) = MixedCorpus[i % MixedCorpus.Length];
            Fuzz.Ratio(s1, s2);
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < ThroughputIterations; i++)
        {
            (string s1, string s2) = MixedCorpus[i % MixedCorpus.Length];
            Fuzz.Ratio(s1, s2);
        }

        stopwatch.Stop();

        double comparisonsPerSecond = ThroughputIterations / stopwatch.Elapsed.TotalSeconds;
        _output.WriteLine($"Mixed-corpus Fuzz.Ratio throughput: {comparisonsPerSecond:N0} comparisons/second");
        Assert.True(
            comparisonsPerSecond > MinimumComparisonsPerSecond,
            $"Expected more than {MinimumComparisonsPerSecond:N0} comparisons/second, measured {comparisonsPerSecond:N0}");
    }

    [Fact]
    public void Ratio_scales_linearly_in_text_length_for_short_patterns()
    {
        const string pattern = "hgfedcbahgfedcbahgfedcbahgfedcba";
        string smallText = string.Concat(Enumerable.Repeat("abcdefgh", 8));
        string largeText = string.Concat(Enumerable.Repeat("abcdefgh", 128));
        int smallIterations = 16_000;
        int largeIterations = 1_000;

        for (int i = 0; i < 200; i++)
        {
            Fuzz.Ratio(pattern, smallText);
            Fuzz.Ratio(pattern, largeText);
        }

        double bestSmall = double.MaxValue;
        double bestLarge = double.MaxValue;
        for (int repeat = 0; repeat < LinearityRepeats; repeat++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < smallIterations; i++)
            {
                Fuzz.Ratio(pattern, smallText);
            }

            stopwatch.Stop();
            bestSmall = Math.Min(bestSmall, stopwatch.Elapsed.TotalSeconds);

            stopwatch.Restart();
            for (int i = 0; i < largeIterations; i++)
            {
                Fuzz.Ratio(pattern, largeText);
            }

            stopwatch.Stop();
            bestLarge = Math.Min(bestLarge, stopwatch.Elapsed.TotalSeconds);
        }

        double ratio = bestLarge / bestSmall;
        _output.WriteLine($"Equal-character workload ratio (large/small): {ratio:F2} (1.0 is perfectly linear)");
        Assert.True(ratio < MaxLinearityRatio, $"Expected near-linear scaling in text length, measured ratio {ratio:F2}");
    }

    [Fact]
    public void Ratio_hot_path_allocates_zero_bytes()
    {
        const string s1 = "the quick brown fox jumps over the lazy dog";
        const string s2 = "the quick brown fox jumped over the lazy dogs";
        for (int i = 0; i < ZeroAllocationWarmup; i++)
        {
            Fuzz.Ratio(s1, s2);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < ZeroAllocationIterations; i++)
        {
            Fuzz.Ratio(s1, s2);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        _output.WriteLine($"Bytes allocated across {ZeroAllocationIterations:N0} Fuzz.Ratio calls: {allocated}");
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Levenshtein_with_tight_cutoff_is_much_faster_than_without()
    {
        var random = new Random(1234);
        string s1 = NaiveReference.RandomString(random, "abcdefghij", 4000);
        string s2 = NaiveReference.RandomString(random, "abcdefghij", 4000);
        const int tightCutoff = 5;

        for (int i = 0; i < 3; i++)
        {
            Distance.Levenshtein(s1, s2);
            Distance.Levenshtein(s1, s2, tightCutoff);
        }

        Stopwatch full = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++)
        {
            Distance.Levenshtein(s1, s2);
        }

        full.Stop();

        Stopwatch cut = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++)
        {
            Distance.Levenshtein(s1, s2, tightCutoff);
        }

        cut.Stop();

        _output.WriteLine($"Full: {full.Elapsed.TotalMilliseconds:F2} ms, cutoff {tightCutoff}: {cut.Elapsed.TotalMilliseconds:F2} ms");
        Assert.True(
            cut.Elapsed < full.Elapsed,
            "A tight scoreCutoff must let the kernel exit early and run faster than the full computation.");
    }
}
