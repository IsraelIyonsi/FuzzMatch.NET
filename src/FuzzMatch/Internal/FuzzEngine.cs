namespace FuzzMatch.Internal;

internal static class FuzzEngine
{
    internal const double MaxScore = 100.0;
    private const double UnbaseScale = 0.95;
    private const double PartialScaleNear = 0.9;
    private const double PartialScaleFar = 0.6;
    private const double TokenBranchLengthRatio = 1.5;
    private const double PartialScaleLengthBoundary = 8.0;
    private const char TokenSeparator = ' ';

    internal static double Ratio(string s1, string s2, double scoreCutoff) =>
        IndelKernel.NormalizedSimilarity(s1, s2, scoreCutoff / MaxScore) * MaxScore;

    internal static double QRatio(string s1, string s2, double scoreCutoff) =>
        s1.Length == 0 || s2.Length == 0 ? 0.0 : Ratio(s1, s2, scoreCutoff);

    internal static double PartialRatio(string s1, string s2, double scoreCutoff) =>
        PartialRatioKernel.Score(s1, s2, scoreCutoff);

    internal static double TokenSortRatio(string s1, string s2, double scoreCutoff) =>
        Ratio(SortedTokenJoin(s1), SortedTokenJoin(s2), scoreCutoff);

    internal static double PartialTokenSortRatio(string s1, string s2, double scoreCutoff) =>
        PartialRatio(SortedTokenJoin(s1), SortedTokenJoin(s2), scoreCutoff);

    internal static double TokenSetRatio(string s1, string s2, double scoreCutoff)
    {
        HashSet<string> tokensA = new(SplitTokens(s1), StringComparer.Ordinal);
        HashSet<string> tokensB = new(SplitTokens(s2), StringComparer.Ordinal);
        if (tokensA.Count == 0 || tokensB.Count == 0)
        {
            return 0.0;
        }

        List<string> intersection = [];
        List<string> onlyInA = [];
        List<string> onlyInB = [];
        foreach (string token in tokensA)
        {
            (tokensB.Contains(token) ? intersection : onlyInA).Add(token);
        }

        foreach (string token in tokensB)
        {
            if (!tokensA.Contains(token))
            {
                onlyInB.Add(token);
            }
        }

        if (intersection.Count > 0 && (onlyInA.Count == 0 || onlyInB.Count == 0))
        {
            return MaxScore;
        }

        onlyInA.Sort(StringComparer.Ordinal);
        onlyInB.Sort(StringComparer.Ordinal);
        string joinedOnlyInA = string.Join(TokenSeparator, onlyInA);
        string joinedOnlyInB = string.Join(TokenSeparator, onlyInB);

        int onlyInALength = joinedOnlyInA.Length;
        int onlyInBLength = joinedOnlyInB.Length;
        int intersectionLength = JoinedLength(intersection);
        int intersectionSeparator = intersectionLength != 0 ? 1 : 0;
        int sectWithALength = intersectionLength + intersectionSeparator + onlyInALength;
        int sectWithBLength = intersectionLength + intersectionSeparator + onlyInBLength;

        double result = 0.0;
        int cutoffDistance = (int)Math.Ceiling((sectWithALength + sectWithBLength) * (1.0 - scoreCutoff / MaxScore));
        int distance = IndelKernel.Distance(joinedOnlyInA, joinedOnlyInB, cutoffDistance);
        if (distance <= cutoffDistance)
        {
            result = NormalizedScore(distance, sectWithALength + sectWithBLength, scoreCutoff);
        }

        if (intersectionLength == 0)
        {
            return result;
        }

        int sectWithADistance = intersectionSeparator + onlyInALength;
        double sectWithARatio = NormalizedScore(sectWithADistance, intersectionLength + sectWithALength, scoreCutoff);
        int sectWithBDistance = intersectionSeparator + onlyInBLength;
        double sectWithBRatio = NormalizedScore(sectWithBDistance, intersectionLength + sectWithBLength, scoreCutoff);

        return Math.Max(result, Math.Max(sectWithARatio, sectWithBRatio));
    }

    internal static double TokenRatio(string s1, string s2, double scoreCutoff) =>
        Math.Max(TokenSetRatio(s1, s2, scoreCutoff), TokenSortRatio(s1, s2, scoreCutoff));

    internal static double PartialTokenSetRatio(string s1, string s2, double scoreCutoff)
    {
        HashSet<string> tokensA = new(SplitTokens(s1), StringComparer.Ordinal);
        HashSet<string> tokensB = new(SplitTokens(s2), StringComparer.Ordinal);
        if (tokensA.Count == 0 || tokensB.Count == 0)
        {
            return 0.0;
        }

        if (tokensA.Overlaps(tokensB))
        {
            return MaxScore;
        }

        return PartialRatio(SortedSetJoin(tokensA, tokensB), SortedSetJoin(tokensB, tokensA), scoreCutoff);
    }

    internal static double PartialTokenRatio(string s1, string s2, double scoreCutoff)
    {
        string[] splitA = SplitTokens(s1);
        string[] splitB = SplitTokens(s2);
        HashSet<string> tokensA = new(splitA, StringComparer.Ordinal);
        HashSet<string> tokensB = new(splitB, StringComparer.Ordinal);
        if (tokensA.Overlaps(tokensB))
        {
            return MaxScore;
        }

        List<string> onlyInA = Difference(tokensA, tokensB);
        List<string> onlyInB = Difference(tokensB, tokensA);

        Array.Sort(splitA, StringComparer.Ordinal);
        Array.Sort(splitB, StringComparer.Ordinal);
        double result = PartialRatio(string.Join(TokenSeparator, splitA), string.Join(TokenSeparator, splitB), scoreCutoff);

        if (splitA.Length == onlyInA.Count && splitB.Length == onlyInB.Count)
        {
            return result;
        }

        double diffCutoff = Math.Max(scoreCutoff, result);
        onlyInA.Sort(StringComparer.Ordinal);
        onlyInB.Sort(StringComparer.Ordinal);
        double diffScore = PartialRatio(
            string.Join(TokenSeparator, onlyInA), string.Join(TokenSeparator, onlyInB), diffCutoff);
        return Math.Max(result, diffScore);
    }

    internal static double WRatio(string s1, string s2, double scoreCutoff)
    {
        if (s1.Length == 0 || s2.Length == 0)
        {
            return 0.0;
        }

        int length1 = s1.Length;
        int length2 = s2.Length;
        double lengthRatio = length1 > length2 ? (double)length1 / length2 : (double)length2 / length1;

        double endRatio = Ratio(s1, s2, scoreCutoff);
        if (lengthRatio < TokenBranchLengthRatio)
        {
            double tokenCutoff = Math.Max(scoreCutoff, endRatio) / UnbaseScale;
            double tokenResult = Math.Max(endRatio, TokenRatio(s1, s2, tokenCutoff) * UnbaseScale);
            return tokenResult >= scoreCutoff ? tokenResult : 0.0;
        }

        double partialScale = lengthRatio <= PartialScaleLengthBoundary ? PartialScaleNear : PartialScaleFar;
        double runningCutoff = Math.Max(scoreCutoff, endRatio) / partialScale;
        endRatio = Math.Max(endRatio, PartialRatio(s1, s2, runningCutoff) * partialScale);

        runningCutoff = Math.Max(runningCutoff, endRatio) / UnbaseScale;
        double result = Math.Max(endRatio, PartialTokenRatio(s1, s2, runningCutoff) * UnbaseScale * partialScale);
        return result >= scoreCutoff ? result : 0.0;
    }

    internal static string SortedTokenJoin(string s)
    {
        string[] tokens = SplitTokens(s);
        Array.Sort(tokens, StringComparer.Ordinal);
        return string.Join(TokenSeparator, tokens);
    }

    private static string[] SplitTokens(string s) =>
        s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static List<string> Difference(HashSet<string> from, HashSet<string> other)
    {
        List<string> result = [];
        foreach (string token in from)
        {
            if (!other.Contains(token))
            {
                result.Add(token);
            }
        }

        return result;
    }

    private static string SortedSetJoin(HashSet<string> from, HashSet<string> other)
    {
        List<string> difference = Difference(from, other);
        difference.Sort(StringComparer.Ordinal);
        return string.Join(TokenSeparator, difference);
    }

    private static int JoinedLength(List<string> tokens)
    {
        if (tokens.Count == 0)
        {
            return 0;
        }

        int length = tokens.Count - 1;
        foreach (string token in tokens)
        {
            length += token.Length;
        }

        return length;
    }

    private static double NormalizedScore(int distance, int lengthSum, double scoreCutoff)
    {
        double score = lengthSum != 0 ? MaxScore - MaxScore * distance / lengthSum : MaxScore;
        return score >= scoreCutoff ? score : 0.0;
    }
}
