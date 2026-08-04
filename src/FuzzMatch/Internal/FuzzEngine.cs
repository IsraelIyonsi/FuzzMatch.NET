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

    // Internal threaded cutoffs are derived by dividing by the scale factors, so they can
    // exceed 100 by design: they only ever FILTER candidate sub-scores to 0, never alter a
    // value, and any sub-score they filter could not have won the final max. The slack keeps
    // that invariant exact under floating-point rounding: a sub-score sitting bit-equal on a
    // derived boundary must survive to the final gate, which compares on the 0-100 scale.
    private const double InternalCutoffSlack = 1e-9;

    internal static double Ratio(string s1, string s2, double scoreCutoff) =>
        IndelKernel.Score100(s1, s2, scoreCutoff);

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

        double diffCutoff = Math.Max(0.0, Math.Max(scoreCutoff, result) - InternalCutoffSlack);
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
            double tokenCutoff = Threaded(Math.Max(scoreCutoff, endRatio) / UnbaseScale);
            double tokenResult = Math.Max(endRatio, TokenRatio(s1, s2, tokenCutoff) * UnbaseScale);
            return tokenResult >= scoreCutoff ? tokenResult : 0.0;
        }

        double partialScale = lengthRatio <= PartialScaleLengthBoundary ? PartialScaleNear : PartialScaleFar;
        double runningCutoff = Threaded(Math.Max(scoreCutoff, endRatio) / partialScale);
        endRatio = Math.Max(endRatio, PartialRatio(s1, s2, runningCutoff) * partialScale);

        runningCutoff = Threaded(Math.Max(runningCutoff, endRatio) / UnbaseScale);
        double result = Math.Max(endRatio, PartialTokenRatio(s1, s2, runningCutoff) * UnbaseScale * partialScale);
        return result >= scoreCutoff ? result : 0.0;
    }

    internal static string SortedTokenJoin(string s)
    {
        string[] tokens = SplitTokens(s);
        Array.Sort(tokens, StringComparer.Ordinal);
        return string.Join(TokenSeparator, tokens);
    }

    private static double Threaded(double internalCutoff) =>
        Math.Max(0.0, internalCutoff - InternalCutoffSlack);

    private static string[] SplitTokens(string s)
    {
        List<string>? tokens = null;
        int start = -1;
        for (int i = 0; i < s.Length; i++)
        {
            if (IsTokenSeparator(s[i]))
            {
                if (start >= 0)
                {
                    (tokens ??= []).Add(s[start..i]);
                    start = -1;
                }
            }
            else if (start < 0)
            {
                start = i;
            }
        }

        if (start >= 0)
        {
            (tokens ??= []).Add(s[start..]);
        }

        return tokens is null ? [] : [.. tokens];
    }

    // rapidfuzz's whitespace table for tokenization. Deliberately narrower than
    // char.IsWhiteSpace: U+0085 and U+00A0 are not separators, U+001C..U+001F are.
    private static bool IsTokenSeparator(char c) => c switch
    {
        >= '\u0009' and <= '\u000D' => true,
        >= '\u001C' and <= '\u001F' => true,
        '\u0020' => true,
        '\u1680' => true,
        >= '\u2000' and <= '\u200A' => true,
        '\u2028' or '\u2029' or '\u202F' or '\u205F' or '\u3000' => true,
        _ => false,
    };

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
