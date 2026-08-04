using System.Buffers;
using System.Numerics;

namespace FuzzMatch.Internal;

internal static class LcsKernel
{
    internal const int Unreachable = -1;

    internal static int Similarity(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, int minLcs = 0)
    {
        int prefix = BitParallel.CommonPrefixLength(s1, s2);
        s1 = s1[prefix..];
        s2 = s2[prefix..];
        int suffix = BitParallel.CommonSuffixLength(s1, s2);
        s1 = s1[..^suffix];
        s2 = s2[..^suffix];
        int affix = prefix + suffix;

        if (s1.Length > s2.Length)
        {
            ReadOnlySpan<char> swap = s1;
            s1 = s2;
            s2 = swap;
        }

        if (affix + s1.Length < minLcs)
        {
            return Unreachable;
        }

        if (s1.IsEmpty)
        {
            return affix;
        }

        int middleMin = Math.Max(0, minLcs - affix);
        int middle = s1.Length <= BitParallel.SingleWordMaxLength
            ? SimilaritySmall(s1, s2, middleMin)
            : SimilarityBlock(s1, s2, middleMin);
        return middle == Unreachable ? Unreachable : affix + middle;
    }

    private static int SimilaritySmall(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text, int minLcs)
    {
        Span<char> keys = stackalloc char[BitParallel.SingleWordMaxLength];
        Span<ulong> masks = stackalloc ulong[BitParallel.SingleWordMaxLength];
        BitParallel.BuildMask64(pattern, keys, masks, out int keyCount);
        return SimilaritySmallCore(keys, masks, keyCount, pattern.Length, text, minLcs);
    }

    internal static int SimilaritySmallCore(
        ReadOnlySpan<char> keys,
        ReadOnlySpan<ulong> masks,
        int keyCount,
        int patternLength,
        ReadOnlySpan<char> text,
        int minLcs)
    {
        ulong validBits = BitParallel.LowBitsMask(patternLength);
        ulong state = validBits;
        int untilCheck = BitParallel.AbandonCheckInterval;
        for (int j = 0; j < text.Length; j++)
        {
            ulong matches = BitParallel.Lookup64(keys, keyCount, masks, text[j]);
            if (matches != 0)
            {
                ulong carried = state & matches;
                state = (state + carried) | (state - carried);
            }

            if (minLcs > 0 && --untilCheck == 0)
            {
                untilCheck = BitParallel.AbandonCheckInterval;
                int matchedSoFar = patternLength - BitOperations.PopCount(state & validBits);
                int remaining = text.Length - j - 1;
                if (matchedSoFar + Math.Min(remaining, patternLength - matchedSoFar) < minLcs)
                {
                    return Unreachable;
                }
            }
        }

        int lcs = patternLength - BitOperations.PopCount(state & validBits);
        return lcs < minLcs ? Unreachable : lcs;
    }

    private static int SimilarityBlock(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text, int minLcs)
    {
        int words = BitParallel.WordCount(pattern.Length);
        char[] keysBuffer = ArrayPool<char>.Shared.Rent(pattern.Length);
        try
        {
            int keyCount = BitParallel.BuildDistinctKeys(pattern, keysBuffer);
            ulong[] maskTable = ArrayPool<ulong>.Shared.Rent(keyCount * words);
            ulong[] stateBuffer = ArrayPool<ulong>.Shared.Rent(words);
            try
            {
                ReadOnlySpan<char> keys = keysBuffer.AsSpan(0, keyCount);
                Span<ulong> maskSpan = maskTable.AsSpan(0, keyCount * words);
                BitParallel.BuildBlockMasks(pattern, keys, words, maskSpan);
                return SimilarityBlockCore(
                    keys, maskSpan, words, pattern.Length, text, stateBuffer.AsSpan(0, words), minLcs);
            }
            finally
            {
                ArrayPool<ulong>.Shared.Return(maskTable);
                ArrayPool<ulong>.Shared.Return(stateBuffer);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(keysBuffer);
        }
    }

    internal static int SimilarityBlockCore(
        ReadOnlySpan<char> keys,
        ReadOnlySpan<ulong> maskTable,
        int words,
        int patternLength,
        ReadOnlySpan<char> text,
        Span<ulong> state,
        int minLcs)
    {
        int lastWord = words - 1;
        ulong lastMask = BitParallel.LowBitsMask(patternLength - lastWord * BitParallel.WordBits);
        for (int w = 0; w < lastWord; w++)
        {
            state[w] = ulong.MaxValue;
        }

        state[lastWord] = lastMask;

        int untilCheck = BitParallel.AbandonCheckInterval;
        for (int j = 0; j < text.Length; j++)
        {
            int keyIndex = keys.BinarySearch(text[j]);
            if (keyIndex >= 0)
            {
                int baseIndex = keyIndex * words;
                ulong addCarry = 0;
                ulong subBorrow = 0;
                for (int w = 0; w < words; w++)
                {
                    ulong current = state[w];
                    ulong carried = current & maskTable[baseIndex + w];
                    ulong partialSum = current + carried;
                    ulong carryOut = partialSum < current ? 1UL : 0UL;
                    ulong sum = partialSum + addCarry;
                    if (sum < partialSum)
                    {
                        carryOut = 1;
                    }

                    ulong partialDiff = current - carried;
                    ulong diff = partialDiff - subBorrow;
                    ulong borrowOut = partialDiff < subBorrow ? 1UL : 0UL;

                    state[w] = sum | diff;
                    addCarry = carryOut;
                    subBorrow = borrowOut;
                }
            }

            if (minLcs > 0 && --untilCheck == 0)
            {
                untilCheck = BitParallel.AbandonCheckInterval;
                int matchedSoFar = CountMatched(state, lastWord, lastMask, patternLength);
                int remaining = text.Length - j - 1;
                if (matchedSoFar + Math.Min(remaining, patternLength - matchedSoFar) < minLcs)
                {
                    return Unreachable;
                }
            }
        }

        int lcs = CountMatched(state, lastWord, lastMask, patternLength);
        return lcs < minLcs ? Unreachable : lcs;
    }

    private static int CountMatched(ReadOnlySpan<ulong> state, int lastWord, ulong lastMask, int patternLength)
    {
        int setBits = 0;
        for (int w = 0; w < lastWord; w++)
        {
            setBits += BitOperations.PopCount(state[w]);
        }

        setBits += BitOperations.PopCount(state[lastWord] & lastMask);
        return patternLength - setBits;
    }
}
