namespace FuzzMatch.Tests;

public sealed class CutoffEquivalenceTests
{
    private const int PairCount = 350;
    private const int Seed = 555_123;

    private static readonly string[] Alphabets = ["ab", "abcde", "abcdefghij klm ", "word list of tokens "];

    public static TheoryData<string> ScorerNames { get; } = new()
    {
        nameof(Fuzz.Ratio),
        nameof(Fuzz.PartialRatio),
        nameof(Fuzz.TokenSortRatio),
        nameof(Fuzz.TokenSetRatio),
        nameof(Fuzz.TokenRatio),
        nameof(Fuzz.PartialTokenSortRatio),
        nameof(Fuzz.PartialTokenSetRatio),
        nameof(Fuzz.PartialTokenRatio),
        nameof(Fuzz.WRatio),
        nameof(Fuzz.QRatio),
    };

    [Theory]
    [MemberData(nameof(ScorerNames))]
    public void Scorer_with_cutoff_equals_unfiltered_score_filtered(string scorerName)
    {
        Scorer scorer = Resolve(scorerName);
        var random = new Random(Seed);
        for (int i = 0; i < PairCount; i++)
        {
            string alphabet = Alphabets[random.Next(Alphabets.Length)];
            string s1 = NaiveReference.RandomString(random, alphabet, random.Next(0, 90));
            string s2 = NaiveReference.RandomString(random, alphabet, random.Next(0, 90));
            double cutoff = random.Next(0, 101);

            double unfiltered = scorer(s1, s2, 0.0);
            double expected = unfiltered >= cutoff ? unfiltered : 0.0;
            double actual = scorer(s1, s2, cutoff);
            Assert.True(
                expected == actual,
                $"{scorerName}(\"{s1}\", \"{s2}\", cutoff: {cutoff}) returned {actual:R}; unfiltered score is {unfiltered:R} so {expected:R} was expected");
        }
    }

    [Fact]
    public void Score_exactly_equal_to_the_cutoff_is_kept()
    {
        string s1 = new string('a', 17) + new string('b', 8);
        string s2 = new string('a', 17) + new string('c', 8);
        Assert.Equal(68.0, Fuzz.Ratio(s1, s2));
        Assert.Equal(68.0, Fuzz.Ratio(s1, s2, 68.0));
        Assert.Equal(68.0, Fuzz.QRatio(s1, s2, 68.0));
        Assert.Equal(68.0, Fuzz.TokenSortRatio(s1, s2, 68.0));
    }

    [Theory]
    [MemberData(nameof(ScorerNames))]
    public void Cutoff_equal_to_own_score_always_keeps_the_score(string scorerName)
    {
        Scorer scorer = Resolve(scorerName);
        var random = new Random(Seed + 7);
        for (int i = 0; i < 200; i++)
        {
            string alphabet = Alphabets[random.Next(Alphabets.Length)];
            string s1 = NaiveReference.RandomString(random, alphabet, random.Next(1, 80));
            string s2 = NaiveReference.RandomString(random, alphabet, random.Next(1, 80));
            double score = scorer(s1, s2, 0.0);
            if (score <= 0.0 || score >= 100.0)
            {
                continue;
            }

            double atOwnScore = scorer(s1, s2, score);
            Assert.True(
                score == atOwnScore,
                $"{scorerName}(\"{s1}\", \"{s2}\") scored {score:R} but returned {atOwnScore:R} at its own score as cutoff");
        }
    }

    [Fact]
    public void Distance_metrics_with_cutoff_equal_unfiltered_distance_capped()
    {
        var random = new Random(Seed + 1);
        for (int i = 0; i < PairCount; i++)
        {
            string alphabet = Alphabets[random.Next(Alphabets.Length)];
            string s1 = NaiveReference.RandomString(random, alphabet, random.Next(0, 150));
            string s2 = NaiveReference.RandomString(random, alphabet, random.Next(0, 150));
            int cutoff = random.Next(0, 160);

            AssertCapped(Distance.Levenshtein(s1, s2), Distance.Levenshtein(s1, s2, cutoff), cutoff);
            AssertCapped(Distance.Indel(s1, s2), Distance.Indel(s1, s2, cutoff), cutoff);
            AssertCapped(Distance.LcsSeq(s1, s2), Distance.LcsSeq(s1, s2, cutoff), cutoff);

            double normalizedCutoff = random.NextDouble();
            AssertFloored(
                Distance.LevenshteinNormalizedSimilarity(s1, s2),
                Distance.LevenshteinNormalizedSimilarity(s1, s2, normalizedCutoff),
                normalizedCutoff);
            AssertFloored(
                Distance.IndelNormalizedSimilarity(s1, s2),
                Distance.IndelNormalizedSimilarity(s1, s2, normalizedCutoff),
                normalizedCutoff);
            AssertFloored(
                Distance.JaroNormalizedSimilarity(s1, s2),
                Distance.JaroNormalizedSimilarity(s1, s2, normalizedCutoff),
                normalizedCutoff);
            AssertFloored(
                Distance.JaroWinklerNormalizedSimilarity(s1, s2),
                Distance.JaroWinklerNormalizedSimilarity(s1, s2, scoreCutoff: normalizedCutoff),
                normalizedCutoff);
            AssertFloored(
                Distance.LcsSeqNormalizedSimilarity(s1, s2),
                Distance.LcsSeqNormalizedSimilarity(s1, s2, normalizedCutoff),
                normalizedCutoff);
        }
    }

    private static void AssertCapped(int unfiltered, int actual, int cutoff)
    {
        int expected = unfiltered <= cutoff ? unfiltered : cutoff + 1;
        Assert.Equal(expected, actual);
    }

    private static void AssertFloored(double unfiltered, double actual, double cutoff)
    {
        double expected = unfiltered >= cutoff ? unfiltered : 0.0;
        Assert.Equal(expected, actual);
    }

    private static Scorer Resolve(string scorerName) => scorerName switch
    {
        nameof(Fuzz.Ratio) => Fuzz.Ratio,
        nameof(Fuzz.PartialRatio) => Fuzz.PartialRatio,
        nameof(Fuzz.TokenSortRatio) => Fuzz.TokenSortRatio,
        nameof(Fuzz.TokenSetRatio) => Fuzz.TokenSetRatio,
        nameof(Fuzz.TokenRatio) => Fuzz.TokenRatio,
        nameof(Fuzz.PartialTokenSortRatio) => Fuzz.PartialTokenSortRatio,
        nameof(Fuzz.PartialTokenSetRatio) => Fuzz.PartialTokenSetRatio,
        nameof(Fuzz.PartialTokenRatio) => Fuzz.PartialTokenRatio,
        nameof(Fuzz.WRatio) => Fuzz.WRatio,
        nameof(Fuzz.QRatio) => Fuzz.QRatio,
        _ => throw new ArgumentOutOfRangeException(nameof(scorerName), scorerName, "Unknown scorer."),
    };
}
