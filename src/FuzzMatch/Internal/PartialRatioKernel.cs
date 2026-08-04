using System.Buffers;

namespace FuzzMatch.Internal;

internal static class PartialRatioKernel
{
    private const double PerfectScore = 100.0;
    private const double PerfectFraction = 1.0;

    // The window scan works on the 0..1 scale while the final gate compares on the 0..100
    // scale, so the internal cutoff is slackened: it must stay conservative (never drop a
    // window whose scaled score would pass the final gate), and the final gate is exact.
    private const double NormalizedCutoffSlack = 1e-9;

    internal static double Score(string s1, string s2, double scoreCutoff)
    {
        if (s1.Length == 0 && s2.Length == 0)
        {
            return PerfectScore;
        }

        string shorter = s1;
        string longer = s2;
        if (s1.Length > s2.Length)
        {
            shorter = s2;
            longer = s1;
        }

        double best = BestAlignment(shorter, longer, Normalized(scoreCutoff));
        if (best != PerfectScore && s1.Length == s2.Length)
        {
            double swappedCutoff = Math.Max(scoreCutoff, best);
            double swapped = BestAlignment(longer, shorter, Normalized(swappedCutoff));
            best = Math.Max(best, swapped);
        }

        return best >= scoreCutoff ? best : 0.0;
    }

    private static double Normalized(double scoreCutoff) =>
        Math.Max(0.0, scoreCutoff / PerfectScore - NormalizedCutoffSlack);

    private static double BestAlignment(string needle, string haystack, double normalizedCutoff)
    {
        if (needle.Length == 0)
        {
            return 0.0;
        }

        if (needle.Length <= BitParallel.SingleWordMaxLength)
        {
            Span<char> keys = stackalloc char[BitParallel.SingleWordMaxLength];
            Span<ulong> masks = stackalloc ulong[BitParallel.SingleWordMaxLength];
            BitParallel.BuildMask64(needle, keys, masks, out int keyCount);
            return ScanWindows(needle, haystack, normalizedCutoff, keys[..keyCount], masks, keyCount, 0, default);
        }

        int words = BitParallel.WordCount(needle.Length);
        char[] keysBuffer = ArrayPool<char>.Shared.Rent(needle.Length);
        try
        {
            int keyCount = BitParallel.BuildDistinctKeys(needle, keysBuffer);
            ulong[] maskTable = ArrayPool<ulong>.Shared.Rent(keyCount * words);
            ulong[] stateBuffer = ArrayPool<ulong>.Shared.Rent(words);
            try
            {
                Span<ulong> maskSpan = maskTable.AsSpan(0, keyCount * words);
                BitParallel.BuildBlockMasks(needle, keysBuffer.AsSpan(0, keyCount), words, maskSpan);
                return ScanWindows(
                    needle,
                    haystack,
                    normalizedCutoff,
                    keysBuffer.AsSpan(0, keyCount),
                    maskSpan,
                    keyCount,
                    words,
                    stateBuffer.AsSpan(0, words));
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

    private static double ScanWindows(
        ReadOnlySpan<char> needle,
        ReadOnlySpan<char> haystack,
        double normalizedCutoff,
        ReadOnlySpan<char> keys,
        ReadOnlySpan<ulong> masks,
        int keyCount,
        int words,
        Span<ulong> blockState)
    {
        int needleLength = needle.Length;
        int haystackLength = haystack.Length;
        double best = 0.0;
        double runningCutoff = normalizedCutoff;

        for (int i = 1; i < needleLength && i <= haystackLength; i++)
        {
            if (keys.BinarySearch(haystack[i - 1]) < 0)
            {
                continue;
            }

            if (!TryImprove(needle, haystack[..i], keys, masks, keyCount, words, blockState, ref best, ref runningCutoff))
            {
                continue;
            }

            if (best == PerfectFraction)
            {
                return PerfectScore;
            }
        }

        for (int i = 0; i < haystackLength - needleLength; i++)
        {
            if (keys.BinarySearch(haystack[i + needleLength - 1]) < 0)
            {
                continue;
            }

            if (!TryImprove(
                    needle, haystack.Slice(i, needleLength), keys, masks, keyCount, words, blockState, ref best, ref runningCutoff))
            {
                continue;
            }

            if (best == PerfectFraction)
            {
                return PerfectScore;
            }
        }

        for (int i = Math.Max(0, haystackLength - needleLength); i < haystackLength; i++)
        {
            if (keys.BinarySearch(haystack[i]) < 0)
            {
                continue;
            }

            if (!TryImprove(needle, haystack[i..], keys, masks, keyCount, words, blockState, ref best, ref runningCutoff))
            {
                continue;
            }

            if (best == PerfectFraction)
            {
                return PerfectScore;
            }
        }

        return best * PerfectScore;
    }

    private static bool TryImprove(
        ReadOnlySpan<char> needle,
        ReadOnlySpan<char> window,
        ReadOnlySpan<char> keys,
        ReadOnlySpan<ulong> masks,
        int keyCount,
        int words,
        Span<ulong> blockState,
        ref double best,
        ref double runningCutoff)
    {
        int lengthSum = needle.Length + window.Length;
        int minLcs = IndelKernel.MinimumLcsForCutoff(lengthSum, runningCutoff);
        int lcs = words == 0
            ? LcsKernel.SimilaritySmallCore(keys, masks, keyCount, needle.Length, window, minLcs)
            : LcsKernel.SimilarityBlockCore(keys, masks, words, needle.Length, window, blockState, minLcs);
        if (lcs == LcsKernel.Unreachable)
        {
            return false;
        }

        int distance = lengthSum - 2 * lcs;
        double similarity = 1.0 - (double)distance / lengthSum;
        if (similarity < runningCutoff || similarity <= best)
        {
            return false;
        }

        best = similarity;
        runningCutoff = similarity;
        return true;
    }
}
