namespace FuzzMatch.Internal;

internal static class BitParallel
{
    internal const int WordBits = 64;
    internal const int SingleWordMaxLength = 64;
    internal const int AbandonCheckInterval = 64;

    internal static ulong LowBitsMask(int bitCount) =>
        bitCount == WordBits ? ulong.MaxValue : (1UL << bitCount) - 1;

    internal static int WordCount(int patternLength) =>
        (patternLength + WordBits - 1) >> 6;

    internal static void BuildMask64(ReadOnlySpan<char> pattern, Span<char> keys, Span<ulong> masks, out int keyCount)
    {
        keyCount = 0;
        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i];
            int index = keys[..keyCount].BinarySearch(c);
            if (index < 0)
            {
                int insertAt = ~index;
                for (int k = keyCount; k > insertAt; k--)
                {
                    keys[k] = keys[k - 1];
                    masks[k] = masks[k - 1];
                }

                keys[insertAt] = c;
                masks[insertAt] = 0;
                keyCount++;
                index = insertAt;
            }

            masks[index] |= 1UL << i;
        }
    }

    internal static ulong Lookup64(ReadOnlySpan<char> keys, int keyCount, ReadOnlySpan<ulong> masks, char c)
    {
        int index = keys[..keyCount].BinarySearch(c);
        return index >= 0 ? masks[index] : 0UL;
    }

    internal static int BuildDistinctKeys(ReadOnlySpan<char> pattern, Span<char> keys)
    {
        pattern.CopyTo(keys);
        Span<char> slice = keys[..pattern.Length];
        slice.Sort();
        int count = 0;
        for (int i = 0; i < slice.Length; i++)
        {
            if (count == 0 || slice[i] != slice[count - 1])
            {
                slice[count++] = slice[i];
            }
        }

        return count;
    }

    internal static void BuildBlockMasks(
        ReadOnlySpan<char> pattern,
        ReadOnlySpan<char> keys,
        int words,
        Span<ulong> maskTable)
    {
        maskTable.Clear();
        for (int i = 0; i < pattern.Length; i++)
        {
            int index = keys.BinarySearch(pattern[i]);
            maskTable[index * words + (i >> 6)] |= 1UL << (i & (WordBits - 1));
        }
    }

    internal static int CommonPrefixLength(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2)
    {
        int limit = Math.Min(s1.Length, s2.Length);
        int i = 0;
        while (i < limit && s1[i] == s2[i])
        {
            i++;
        }

        return i;
    }

    internal static int CommonSuffixLength(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2)
    {
        int limit = Math.Min(s1.Length, s2.Length);
        int i = 0;
        while (i < limit && s1[s1.Length - 1 - i] == s2[s2.Length - 1 - i])
        {
            i++;
        }

        return i;
    }
}
