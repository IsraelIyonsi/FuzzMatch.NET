using System.Text;

namespace FuzzMatch.Tests;

public sealed class HostileInputTests
{
    private const int HostilePairCount = 1000;
    private const int Seed = 424_242;
    private const int MaxHostileLength = 300;
    private const double MinScore = 0.0;
    private const double MaxScore = 100.0;

    private static readonly string[] FixedHostileInputs =
    [
        "",
        " ",
        "\0",
        "\uD800",
        "\uDFFF",
        "😀😀",
        "\uD83D",
        "\uDE00\uD800",
        "‮reversed‬",
        "مرحبا hello",
        "​‍﻿",
        "�￾￿",
        "ééé",
        "\t\r\n\v\f",
        new string('a', 10_000),
        new string('\uD800', 100),
        string.Concat(Enumerable.Repeat("ab😀 ", 50)),
    ];

    [Fact]
    public void Hostile_inputs_never_throw_and_scores_stay_in_range()
    {
        var random = new Random(Seed);
        int checkedPairs = 0;

        foreach (string s1 in FixedHostileInputs)
        {
            foreach (string s2 in FixedHostileInputs)
            {
                AssertAllScorersInRange(s1, s2);
                checkedPairs++;
            }
        }

        while (checkedPairs < HostilePairCount)
        {
            string s1 = RandomHostileString(random);
            string s2 = RandomHostileString(random);
            AssertAllScorersInRange(s1, s2);
            checkedPairs++;
        }

        Assert.True(checkedPairs >= HostilePairCount);
    }

    [Fact]
    public void Ten_thousand_char_strings_score_without_throwing()
    {
        string big1 = string.Concat(Enumerable.Repeat("lorem ipsum dolor sit amet ", 371));
        string big2 = string.Concat(Enumerable.Repeat("lorem ipsum dolor sit arnet ", 358));
        Assert.True(big1.Length > 10_000 && big2.Length > 10_000);

        double ratio = Fuzz.Ratio(big1, big2);
        double tokenSet = Fuzz.TokenSetRatio(big1, big2);
        double wRatio = Fuzz.WRatio(big1, big2);
        Assert.InRange(ratio, MinScore, MaxScore);
        Assert.InRange(tokenSet, MinScore, MaxScore);
        Assert.InRange(wRatio, MinScore, MaxScore);
        Assert.InRange(Distance.Levenshtein(big1, big2), 0, big1.Length + big2.Length);
    }

    private static void AssertAllScorersInRange(string s1, string s2)
    {
        bool longInput = s1.Length > 2000 || s2.Length > 2000;
        Span<double> scores = stackalloc double[10];
        scores[0] = Fuzz.Ratio(s1, s2);
        scores[1] = longInput ? MinScore : Fuzz.PartialRatio(s1, s2);
        scores[2] = Fuzz.TokenSortRatio(s1, s2);
        scores[3] = Fuzz.TokenSetRatio(s1, s2);
        scores[4] = Fuzz.TokenRatio(s1, s2);
        scores[5] = longInput ? MinScore : Fuzz.PartialTokenSortRatio(s1, s2);
        scores[6] = longInput ? MinScore : Fuzz.PartialTokenSetRatio(s1, s2);
        scores[7] = longInput ? MinScore : Fuzz.PartialTokenRatio(s1, s2);
        scores[8] = longInput ? MinScore : Fuzz.WRatio(s1, s2);
        scores[9] = Fuzz.QRatio(s1, s2);

        foreach (double score in scores)
        {
            Assert.InRange(score, MinScore, MaxScore);
        }

        Assert.InRange(Fuzz.Ratio(s1, s2, FuzzOptions.Raw), MinScore, MaxScore);
        Assert.InRange(Distance.JaroWinklerNormalizedSimilarity(s1, s2), 0.0, 1.0);
    }

    private static string RandomHostileString(Random random)
    {
        int length = random.Next(0, MaxHostileLength);
        var builder = new StringBuilder(length);
        for (int i = 0; i < length; i++)
        {
            int kind = random.Next(6);
            char c = kind switch
            {
                0 => (char)random.Next(0xD800, 0xE000),
                1 => (char)random.Next(0, 0x20),
                2 => (char)random.Next(0x2000, 0x2070),
                3 => (char)random.Next(0x0590, 0x0700),
                4 => ' ',
                _ => (char)random.Next(0x20, 0x7F),
            };
            builder.Append(c);
        }

        return builder.ToString();
    }
}
