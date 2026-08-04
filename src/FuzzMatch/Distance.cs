using FuzzMatch.Internal;

namespace FuzzMatch;

/// <summary>
/// String distance kernels with rapidfuzz semantics. Distances count edit operations;
/// each metric also has a normalized similarity in the range 0..1. Integer <c>scoreCutoff</c>
/// values are a maximum distance: when the real distance exceeds the cutoff,
/// <c>scoreCutoff + 1</c> is returned. Normalized <c>scoreCutoff</c> values are a minimum
/// similarity: results below the cutoff are returned as 0. Cutoffs let the kernels stop early.
/// Inputs are compared exactly as given; no preprocessing is applied.
/// </summary>
public static class Distance
{
    private const double NoNormalizedCutoff = 0.0;
    private const double NoDistanceCutoff = 1.0;
    private const double DefaultJaroWinklerPrefixWeight = 0.1;
    private const double MaxJaroWinklerPrefixWeight = 0.25;
    private const double CutoffSafetyEpsilon = 1e-9;
    private const double PerfectSimilarity = 1.0;

    /// <summary>
    /// Levenshtein distance with uniform weights: the minimum number of insertions,
    /// deletions, and substitutions turning one string into the other.
    /// </summary>
    public static int Levenshtein(string s1, string s2, int? scoreCutoff = null)
    {
        ValidatePair(s1, s2);
        int cutoff = ValidateIntCutoff(scoreCutoff);
        return LevenshteinKernel.Distance(s1, s2, cutoff);
    }

    /// <summary>
    /// Levenshtein similarity normalized to 0..1 as <c>1 - distance / max(len1, len2)</c>.
    /// </summary>
    public static double LevenshteinNormalizedSimilarity(string s1, string s2, double scoreCutoff = NoNormalizedCutoff)
    {
        ValidatePair(s1, s2);
        ValidateNormalizedCutoff(scoreCutoff);
        int maximum = Math.Max(s1.Length, s2.Length);
        if (maximum == 0)
        {
            return PerfectSimilarity;
        }

        int distanceCutoff = DistanceCutoffFor(scoreCutoff, maximum);
        int distance = LevenshteinKernel.Distance(s1, s2, distanceCutoff);
        return NormalizeDistance(distance, distanceCutoff, maximum, scoreCutoff);
    }

    /// <summary>
    /// Indel distance: the minimum number of insertions and deletions turning one string into
    /// the other (Levenshtein with substitutions forbidden). The metric behind <see cref="Fuzz.Ratio(string, string, double)"/>.
    /// </summary>
    public static int Indel(string s1, string s2, int? scoreCutoff = null)
    {
        ValidatePair(s1, s2);
        int cutoff = ValidateIntCutoff(scoreCutoff);
        return IndelKernel.Distance(s1, s2, cutoff);
    }

    /// <summary>
    /// Indel similarity normalized to 0..1 as <c>1 - distance / (len1 + len2)</c>.
    /// </summary>
    public static double IndelNormalizedSimilarity(string s1, string s2, double scoreCutoff = NoNormalizedCutoff)
    {
        ValidatePair(s1, s2);
        ValidateNormalizedCutoff(scoreCutoff);
        return IndelKernel.NormalizedSimilarity(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// Jaro distance as <c>1 - similarity</c>, in the range 0..1. The cutoff is a maximum
    /// distance; results above it are returned as 1.
    /// </summary>
    public static double Jaro(string s1, string s2, double scoreCutoff = NoDistanceCutoff)
    {
        ValidatePair(s1, s2);
        ValidateNormalizedCutoff(scoreCutoff);
        double similarity = JaroKernel.Similarity(s1, s2, PerfectSimilarity - scoreCutoff);
        double distance = PerfectSimilarity - similarity;
        return distance <= scoreCutoff ? distance : NoDistanceCutoff;
    }

    /// <summary>
    /// Jaro similarity in the range 0..1: based on matching characters within a sliding
    /// window and the number of transpositions between them.
    /// </summary>
    public static double JaroNormalizedSimilarity(string s1, string s2, double scoreCutoff = NoNormalizedCutoff)
    {
        ValidatePair(s1, s2);
        ValidateNormalizedCutoff(scoreCutoff);
        return JaroKernel.Similarity(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// Jaro-Winkler distance as <c>1 - similarity</c>, in the range 0..1. The cutoff is a
    /// maximum distance; results above it are returned as 1.
    /// <paramref name="prefixWeight"/> must be between 0 and 0.25 (Winkler's defined range;
    /// anything larger can push the similarity past 1).
    /// </summary>
    public static double JaroWinkler(
        string s1,
        string s2,
        double prefixWeight = DefaultJaroWinklerPrefixWeight,
        double scoreCutoff = NoDistanceCutoff)
    {
        ValidatePair(s1, s2);
        ValidatePrefixWeight(prefixWeight);
        ValidateNormalizedCutoff(scoreCutoff);
        double similarity = JaroKernel.WinklerSimilarity(s1, s2, prefixWeight, PerfectSimilarity - scoreCutoff);
        double distance = PerfectSimilarity - similarity;
        return distance <= scoreCutoff ? distance : NoDistanceCutoff;
    }

    /// <summary>
    /// Jaro-Winkler similarity in the range 0..1: the Jaro similarity boosted for a shared
    /// prefix of up to four characters, weighted by <paramref name="prefixWeight"/>
    /// (0.1 by default, the standard value; must be between 0 and 0.25, Winkler's defined range).
    /// </summary>
    public static double JaroWinklerNormalizedSimilarity(
        string s1,
        string s2,
        double prefixWeight = DefaultJaroWinklerPrefixWeight,
        double scoreCutoff = NoNormalizedCutoff)
    {
        ValidatePair(s1, s2);
        ValidatePrefixWeight(prefixWeight);
        ValidateNormalizedCutoff(scoreCutoff);
        return JaroKernel.WinklerSimilarity(s1, s2, prefixWeight, scoreCutoff);
    }

    /// <summary>
    /// Hamming distance: the number of positions at which the strings differ.
    /// Both strings must have the same length; anything else throws <see cref="ArgumentException"/>.
    /// </summary>
    public static int Hamming(string s1, string s2, int? scoreCutoff = null)
    {
        ValidatePair(s1, s2);
        int cutoff = ValidateIntCutoff(scoreCutoff);
        ValidateEqualLengths(s1, s2);
        int distance = 0;
        for (int i = 0; i < s1.Length; i++)
        {
            if (s1[i] != s2[i])
            {
                distance++;
                if (distance > cutoff)
                {
                    return cutoff + 1;
                }
            }
        }

        return distance;
    }

    /// <summary>
    /// Hamming similarity normalized to 0..1 as <c>1 - distance / length</c>.
    /// Both strings must have the same length; anything else throws <see cref="ArgumentException"/>.
    /// </summary>
    public static double HammingNormalizedSimilarity(string s1, string s2, double scoreCutoff = NoNormalizedCutoff)
    {
        ValidatePair(s1, s2);
        ValidateNormalizedCutoff(scoreCutoff);
        ValidateEqualLengths(s1, s2);
        if (s1.Length == 0)
        {
            return PerfectSimilarity;
        }

        int distance = 0;
        for (int i = 0; i < s1.Length; i++)
        {
            if (s1[i] != s2[i])
            {
                distance++;
            }
        }

        double similarity = PerfectSimilarity - (double)distance / s1.Length;
        return similarity >= scoreCutoff ? similarity : 0.0;
    }

    /// <summary>
    /// Longest common subsequence distance as <c>max(len1, len2) - LcsSeqSimilarity</c>.
    /// </summary>
    public static int LcsSeq(string s1, string s2, int? scoreCutoff = null)
    {
        ValidatePair(s1, s2);
        int cutoff = ValidateIntCutoff(scoreCutoff);
        int maximum = Math.Max(s1.Length, s2.Length);
        int minLcs = cutoff == int.MaxValue ? 0 : Math.Max(0, maximum - cutoff);
        int lcs = LcsKernel.Similarity(s1, s2, minLcs);
        if (lcs == LcsKernel.Unreachable)
        {
            return cutoff + 1;
        }

        int distance = maximum - lcs;
        return distance <= cutoff ? distance : cutoff + 1;
    }

    /// <summary>
    /// The length of the longest common subsequence of the two strings.
    /// The cutoff is a minimum length; results below it are returned as 0.
    /// </summary>
    public static int LcsSeqSimilarity(string s1, string s2, int? scoreCutoff = null)
    {
        ValidatePair(s1, s2);
        int cutoff = scoreCutoff ?? 0;
        if (cutoff < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scoreCutoff), cutoff, "scoreCutoff must not be negative.");
        }

        int lcs = LcsKernel.Similarity(s1, s2, cutoff);
        return lcs == LcsKernel.Unreachable ? 0 : lcs;
    }

    /// <summary>
    /// Longest common subsequence similarity normalized to 0..1 as
    /// <c>LcsSeqSimilarity / max(len1, len2)</c>.
    /// </summary>
    public static double LcsSeqNormalizedSimilarity(string s1, string s2, double scoreCutoff = NoNormalizedCutoff)
    {
        ValidatePair(s1, s2);
        ValidateNormalizedCutoff(scoreCutoff);
        int maximum = Math.Max(s1.Length, s2.Length);
        if (maximum == 0)
        {
            return PerfectSimilarity;
        }

        int minLcs = MinimumLcsFor(scoreCutoff, maximum);
        int lcs = LcsKernel.Similarity(s1, s2, minLcs);
        if (lcs == LcsKernel.Unreachable)
        {
            return 0.0;
        }

        double similarity = (double)lcs / maximum;
        return similarity >= scoreCutoff ? similarity : 0.0;
    }

    private static int DistanceCutoffFor(double scoreCutoff, int maximum)
    {
        double allowed = (PerfectSimilarity - scoreCutoff) * maximum + CutoffSafetyEpsilon;
        return Math.Max(0, (int)Math.Floor(allowed));
    }

    private static int MinimumLcsFor(double scoreCutoff, int maximum)
    {
        if (scoreCutoff <= 0)
        {
            return 0;
        }

        double required = scoreCutoff * maximum - CutoffSafetyEpsilon;
        return required <= 0 ? 0 : (int)Math.Ceiling(required);
    }

    private static double NormalizeDistance(int distance, int distanceCutoff, int maximum, double scoreCutoff)
    {
        if (distance > distanceCutoff)
        {
            return 0.0;
        }

        double similarity = PerfectSimilarity - (double)distance / maximum;
        return similarity >= scoreCutoff ? similarity : 0.0;
    }

    private static void ValidatePair(string s1, string s2)
    {
        ArgumentNullException.ThrowIfNull(s1);
        ArgumentNullException.ThrowIfNull(s2);
    }

    private static int ValidateIntCutoff(int? scoreCutoff)
    {
        if (scoreCutoff is null)
        {
            return int.MaxValue;
        }

        if (scoreCutoff.Value < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scoreCutoff), scoreCutoff.Value, "scoreCutoff must not be negative.");
        }

        return scoreCutoff.Value;
    }

    private static void ValidateNormalizedCutoff(double scoreCutoff)
    {
        if (scoreCutoff is < 0.0 or > 1.0 || double.IsNaN(scoreCutoff))
        {
            throw new ArgumentOutOfRangeException(
                nameof(scoreCutoff), scoreCutoff, "scoreCutoff must be between 0 and 1.");
        }
    }

    private static void ValidatePrefixWeight(double prefixWeight)
    {
        if (prefixWeight is < 0.0 or > MaxJaroWinklerPrefixWeight || double.IsNaN(prefixWeight))
        {
            throw new ArgumentOutOfRangeException(
                nameof(prefixWeight), prefixWeight, "prefixWeight must be between 0 and 0.25.");
        }
    }

    private static void ValidateEqualLengths(string s1, string s2)
    {
        if (s1.Length != s2.Length)
        {
            throw new ArgumentException("Hamming distance requires strings of equal length.", nameof(s2));
        }
    }
}
