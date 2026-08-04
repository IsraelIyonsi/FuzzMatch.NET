namespace FuzzMatch.Internal;

internal static class IndelKernel
{
    internal const int NoCutoff = int.MaxValue;
    private const double CutoffSafetyEpsilon = 1e-9;

    internal static int Distance(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, int cutoff = NoCutoff)
    {
        int maximum = s1.Length + s2.Length;
        int lengthGap = Math.Abs(s1.Length - s2.Length);
        if (lengthGap > cutoff)
        {
            return cutoff + 1;
        }

        int minLcs = cutoff == NoCutoff ? 0 : Math.Max(0, (maximum - cutoff + 1) / 2);
        int lcs = LcsKernel.Similarity(s1, s2, minLcs);
        if (lcs == LcsKernel.Unreachable)
        {
            return cutoff + 1;
        }

        int distance = maximum - 2 * lcs;
        return distance <= cutoff ? distance : cutoff + 1;
    }

    internal static double NormalizedSimilarity(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, double scoreCutoff)
    {
        int maximum = s1.Length + s2.Length;
        if (maximum == 0)
        {
            return 1.0;
        }

        int minLcs = MinimumLcsForCutoff(maximum, scoreCutoff);
        int lcs = LcsKernel.Similarity(s1, s2, minLcs);
        if (lcs == LcsKernel.Unreachable)
        {
            return 0.0;
        }

        int distance = maximum - 2 * lcs;
        double normalizedDistance = (double)distance / maximum;
        double similarity = 1.0 - normalizedDistance;
        return similarity >= scoreCutoff ? similarity : 0.0;
    }

    internal static double Score100(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, double scoreCutoff100)
    {
        const double MaxScore = 100.0;
        int maximum = s1.Length + s2.Length;
        if (maximum == 0)
        {
            return MaxScore >= scoreCutoff100 ? MaxScore : 0.0;
        }

        int minLcs = MinimumLcsForCutoff(maximum, scoreCutoff100 / MaxScore);
        int lcs = LcsKernel.Similarity(s1, s2, minLcs);
        if (lcs == LcsKernel.Unreachable)
        {
            return 0.0;
        }

        int distance = maximum - 2 * lcs;
        double score = (1.0 - (double)distance / maximum) * MaxScore;
        return score >= scoreCutoff100 ? score : 0.0;
    }

    internal static int MinimumLcsForCutoff(int lengthSum, double scoreCutoff)
    {
        if (scoreCutoff <= 0)
        {
            return 0;
        }

        double required = scoreCutoff * lengthSum / 2.0 - CutoffSafetyEpsilon;
        return required <= 0 ? 0 : (int)Math.Ceiling(required);
    }
}
