using System.Buffers;

namespace FuzzMatch.Internal;

internal static class JaroKernel
{
    private const int StackFlagLimit = 512;
    private const double WinklerBoostThreshold = 0.7;
    private const int WinklerMaxPrefixLength = 4;

    internal static double Similarity(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, double scoreCutoff)
    {
        double similarity = SimilarityUnfiltered(s1, s2, scoreCutoff);
        return similarity >= scoreCutoff ? similarity : 0.0;
    }

    internal static double WinklerSimilarity(
        ReadOnlySpan<char> s1,
        ReadOnlySpan<char> s2,
        double prefixWeight,
        double scoreCutoff)
    {
        int maxPrefix = Math.Min(Math.Min(s1.Length, s2.Length), WinklerMaxPrefixLength);
        int prefix = 0;
        while (prefix < maxPrefix && s1[prefix] == s2[prefix])
        {
            prefix++;
        }

        double jaroCutoff = scoreCutoff;
        if (jaroCutoff > WinklerBoostThreshold)
        {
            double prefixSimilarity = prefix * prefixWeight;
            jaroCutoff = prefixSimilarity >= 1.0
                ? WinklerBoostThreshold
                : Math.Max(WinklerBoostThreshold, (prefixSimilarity - jaroCutoff) / (prefixSimilarity - 1.0));
        }

        double similarity = SimilarityUnfiltered(s1, s2, jaroCutoff);
        if (similarity < jaroCutoff)
        {
            similarity = 0.0;
        }

        if (similarity > WinklerBoostThreshold)
        {
            similarity += prefix * prefixWeight * (1.0 - similarity);
            similarity = Math.Min(similarity, 1.0);
        }

        return similarity >= scoreCutoff ? similarity : 0.0;
    }

    private static double SimilarityUnfiltered(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, double scoreCutoff)
    {
        if (s1.IsEmpty && s2.IsEmpty)
        {
            return 1.0;
        }

        int patternLength = s1.Length;
        int textLength = s2.Length;

        if (!PassesLengthFilter(patternLength, textLength, scoreCutoff))
        {
            return 0.0;
        }

        if (patternLength == 1 && textLength == 1)
        {
            return s1[0] == s2[0] ? 1.0 : 0.0;
        }

        int bound;
        if (textLength > patternLength)
        {
            bound = textLength / 2 - 1;
            if (textLength > patternLength + bound)
            {
                s2 = s2[..(patternLength + bound)];
            }
        }
        else
        {
            bound = patternLength / 2 - 1;
            if (patternLength > textLength + bound)
            {
                s1 = s1[..(textLength + bound)];
            }
        }

        int flags1Length = s1.Length;
        int flags2Length = s2.Length;
        bool useStack = flags1Length + flags2Length <= StackFlagLimit;
        bool[]? rented = useStack ? null : ArrayPool<bool>.Shared.Rent(flags1Length + flags2Length);
        Span<bool> flagStorage = useStack
            ? stackalloc bool[StackFlagLimit]
            : rented.AsSpan(0, flags1Length + flags2Length);
        try
        {
            Span<bool> flags1 = flagStorage[..flags1Length];
            Span<bool> flags2 = flagStorage.Slice(flags1Length, flags2Length);
            flags1.Clear();
            flags2.Clear();

            int commonChars = 0;
            for (int i = 0; i < s1.Length; i++)
            {
                char c = s1[i];
                int low = Math.Max(0, i - bound);
                int high = Math.Min(i + bound, s2.Length - 1);
                for (int j = low; j <= high; j++)
                {
                    if (!flags2[j] && s2[j] == c)
                    {
                        flags1[i] = true;
                        flags2[j] = true;
                        commonChars++;
                        break;
                    }
                }
            }

            if (!PassesCommonCharFilter(patternLength, textLength, commonChars, scoreCutoff))
            {
                return 0.0;
            }

            int next = 0;
            int transpositions = 0;
            for (int i = 0; i < s1.Length; i++)
            {
                if (!flags1[i])
                {
                    continue;
                }

                int j = next;
                while (!flags2[j])
                {
                    j++;
                }

                next = j + 1;
                if (s1[i] != s2[j])
                {
                    transpositions++;
                }
            }

            return CalculateSimilarity(patternLength, textLength, commonChars, transpositions);
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<bool>.Shared.Return(rented);
            }
        }
    }

    private static double CalculateSimilarity(int patternLength, int textLength, int commonChars, int transpositions)
    {
        transpositions /= 2;
        double sum = (double)commonChars / patternLength
                     + (double)commonChars / textLength
                     + (commonChars - transpositions) / (double)commonChars;
        return sum / 3.0;
    }

    private static bool PassesLengthFilter(int patternLength, int textLength, double scoreCutoff)
    {
        if (patternLength == 0 || textLength == 0)
        {
            return false;
        }

        int maxCommon = Math.Min(patternLength, textLength);
        return CalculateSimilarity(patternLength, textLength, maxCommon, 0) >= scoreCutoff;
    }

    private static bool PassesCommonCharFilter(int patternLength, int textLength, int commonChars, double scoreCutoff)
    {
        if (commonChars == 0)
        {
            return false;
        }

        return CalculateSimilarity(patternLength, textLength, commonChars, 0) >= scoreCutoff;
    }
}
