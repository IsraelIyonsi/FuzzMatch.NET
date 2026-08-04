using System.Buffers;

namespace FuzzMatch.Internal;

internal static class LevenshteinKernel
{
    internal const int NoCutoff = int.MaxValue;
    private const int TopBitIndex = BitParallel.WordBits - 1;

    internal static int Distance(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, int cutoff = NoCutoff)
    {
        int prefix = BitParallel.CommonPrefixLength(s1, s2);
        s1 = s1[prefix..];
        s2 = s2[prefix..];
        int suffix = BitParallel.CommonSuffixLength(s1, s2);
        s1 = s1[..^suffix];
        s2 = s2[..^suffix];

        if (s1.Length > s2.Length)
        {
            ReadOnlySpan<char> swap = s1;
            s1 = s2;
            s2 = swap;
        }

        if (s2.Length - s1.Length > cutoff)
        {
            return cutoff + 1;
        }

        if (s1.IsEmpty)
        {
            return s2.Length;
        }

        int distance = s1.Length <= BitParallel.SingleWordMaxLength
            ? DistanceSmall(s1, s2, cutoff)
            : DistanceBlock(s1, s2, cutoff);
        return distance <= cutoff ? distance : cutoff + 1;
    }

    private static int DistanceSmall(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text, int cutoff)
    {
        Span<char> keys = stackalloc char[BitParallel.SingleWordMaxLength];
        Span<ulong> masks = stackalloc ulong[BitParallel.SingleWordMaxLength];
        BitParallel.BuildMask64(pattern, keys, masks, out int keyCount);

        int patternLength = pattern.Length;
        ulong verticalPositive = BitParallel.LowBitsMask(patternLength);
        ulong verticalNegative = 0;
        ulong scoreBit = 1UL << (patternLength - 1);
        int score = patternLength;

        for (int j = 0; j < text.Length; j++)
        {
            ulong patternMatch = BitParallel.Lookup64(keys, keyCount, masks, text[j]);
            ulong x = patternMatch | verticalNegative;
            ulong diagonalZero = ((verticalPositive + (x & verticalPositive)) ^ verticalPositive) | x;
            ulong horizontalNegative = verticalPositive & diagonalZero;
            ulong horizontalPositive = verticalNegative | ~(verticalPositive | diagonalZero);

            if ((horizontalPositive & scoreBit) != 0)
            {
                score++;
            }
            else if ((horizontalNegative & scoreBit) != 0)
            {
                score--;
            }

            x = (horizontalPositive << 1) | 1;
            verticalNegative = x & diagonalZero;
            verticalPositive = (horizontalNegative << 1) | ~(x | diagonalZero);

            if (cutoff != NoCutoff && score - (text.Length - j - 1) > cutoff)
            {
                return cutoff + 1;
            }
        }

        return score;
    }

    private static int DistanceBlock(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text, int cutoff)
    {
        int words = BitParallel.WordCount(pattern.Length);
        char[] keysBuffer = ArrayPool<char>.Shared.Rent(pattern.Length);
        try
        {
            int keyCount = BitParallel.BuildDistinctKeys(pattern, keysBuffer);
            ulong[] maskTable = ArrayPool<ulong>.Shared.Rent(keyCount * words);
            ulong[] verticalBuffers = ArrayPool<ulong>.Shared.Rent(words * 2);
            try
            {
                ReadOnlySpan<char> keys = keysBuffer.AsSpan(0, keyCount);
                Span<ulong> maskSpan = maskTable.AsSpan(0, keyCount * words);
                BitParallel.BuildBlockMasks(pattern, keys, words, maskSpan);
                return DistanceBlockCore(
                    keys,
                    maskSpan,
                    words,
                    pattern.Length,
                    text,
                    verticalBuffers.AsSpan(0, words),
                    verticalBuffers.AsSpan(words, words),
                    cutoff);
            }
            finally
            {
                ArrayPool<ulong>.Shared.Return(maskTable);
                ArrayPool<ulong>.Shared.Return(verticalBuffers);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(keysBuffer);
        }
    }

    private static int DistanceBlockCore(
        ReadOnlySpan<char> keys,
        ReadOnlySpan<ulong> maskTable,
        int words,
        int patternLength,
        ReadOnlySpan<char> text,
        Span<ulong> verticalPositive,
        Span<ulong> verticalNegative,
        int cutoff)
    {
        int lastWord = words - 1;
        int lastBitIndex = (patternLength - 1) & (BitParallel.WordBits - 1);
        for (int w = 0; w < words; w++)
        {
            verticalPositive[w] = ulong.MaxValue;
            verticalNegative[w] = 0;
        }

        int score = patternLength;
        for (int j = 0; j < text.Length; j++)
        {
            int keyIndex = keys.BinarySearch(text[j]);
            int baseIndex = keyIndex * words;
            int horizontalIn = 1;
            for (int w = 0; w < words; w++)
            {
                ulong equal = keyIndex >= 0 ? maskTable[baseIndex + w] : 0UL;
                ulong positive = verticalPositive[w];
                ulong negative = verticalNegative[w];
                ulong horizontalInNegative = horizontalIn < 0 ? 1UL : 0UL;

                ulong xVertical = equal | negative;
                equal |= horizontalInNegative;
                ulong xHorizontal = (((equal & positive) + positive) ^ positive) | equal;
                ulong horizontalPositive = negative | ~(xHorizontal | positive);
                ulong horizontalNegative = positive & xHorizontal;

                if (w == lastWord)
                {
                    score += (int)((horizontalPositive >> lastBitIndex) & 1);
                    score -= (int)((horizontalNegative >> lastBitIndex) & 1);
                }

                int horizontalOut = 0;
                if ((horizontalPositive >> TopBitIndex) != 0)
                {
                    horizontalOut = 1;
                }
                else if ((horizontalNegative >> TopBitIndex) != 0)
                {
                    horizontalOut = -1;
                }

                horizontalPositive <<= 1;
                horizontalNegative <<= 1;
                horizontalNegative |= horizontalInNegative;
                if (horizontalIn > 0)
                {
                    horizontalPositive |= 1;
                }

                verticalPositive[w] = horizontalNegative | ~(xVertical | horizontalPositive);
                verticalNegative[w] = horizontalPositive & xVertical;
                horizontalIn = horizontalOut;
            }

            if (cutoff != NoCutoff && score - (text.Length - j - 1) > cutoff)
            {
                return cutoff + 1;
            }
        }

        return score;
    }
}
