namespace FuzzMatch.Tests;

internal static class NaiveReference
{
    internal static int Levenshtein(string s1, string s2)
    {
        int[] previous = new int[s2.Length + 1];
        int[] current = new int[s2.Length + 1];
        for (int j = 0; j <= s2.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= s1.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= s2.Length; j++)
            {
                int substitution = previous[j - 1] + (s1[i - 1] == s2[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j] + 1, current[j - 1] + 1));
            }

            (previous, current) = (current, previous);
        }

        return previous[s2.Length];
    }

    internal static int LcsLength(string s1, string s2)
    {
        int[] previous = new int[s2.Length + 1];
        int[] current = new int[s2.Length + 1];
        for (int i = 1; i <= s1.Length; i++)
        {
            for (int j = 1; j <= s2.Length; j++)
            {
                current[j] = s1[i - 1] == s2[j - 1]
                    ? previous[j - 1] + 1
                    : Math.Max(previous[j], current[j - 1]);
            }

            (previous, current) = (current, previous);
        }

        return previous[s2.Length];
    }

    internal static int IndelDistance(string s1, string s2) =>
        s1.Length + s2.Length - 2 * LcsLength(s1, s2);

    internal static double IndelNormalizedSimilarity(string s1, string s2)
    {
        int maximum = s1.Length + s2.Length;
        return maximum == 0 ? 1.0 : 1.0 - (double)IndelDistance(s1, s2) / maximum;
    }

    internal static string RandomString(Random random, string alphabet, int length)
    {
        char[] buffer = new char[length];
        for (int i = 0; i < length; i++)
        {
            buffer[i] = alphabet[random.Next(alphabet.Length)];
        }

        return new string(buffer);
    }
}
