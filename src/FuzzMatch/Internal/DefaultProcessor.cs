using System.Globalization;

namespace FuzzMatch.Internal;

internal static class DefaultProcessor
{
    private const char Separator = ' ';
    private const char LatinCapitalIWithDotAbove = 'İ';
    private const char LatinSmallI = 'i';

    internal static string Process(string input)
    {
        int start = 0;
        while (start < input.Length && !IsAlphanumeric(input[start]))
        {
            start++;
        }

        int end = input.Length - 1;
        while (end > start && !IsAlphanumeric(input[end]))
        {
            end--;
        }

        if (start > end)
        {
            return string.Empty;
        }

        bool unchanged = start == 0 && end == input.Length - 1;
        if (unchanged)
        {
            for (int i = start; i <= end; i++)
            {
                char c = input[i];
                if (IsAlphanumeric(c))
                {
                    if (ToLower(c) != c)
                    {
                        unchanged = false;
                        break;
                    }
                }
                else if (c != Separator)
                {
                    unchanged = false;
                    break;
                }
            }
        }

        if (unchanged)
        {
            return input;
        }

        return string.Create(end - start + 1, (input, start), static (destination, state) =>
        {
            (string source, int offset) = state;
            for (int i = 0; i < destination.Length; i++)
            {
                char c = source[offset + i];
                destination[i] = IsAlphanumeric(c) ? ToLower(c) : Separator;
            }
        });
    }

    private static char ToLower(char c) =>
        c == LatinCapitalIWithDotAbove ? LatinSmallI : char.ToLowerInvariant(c);

    internal static bool IsAlphanumeric(char c)
    {
        if (c < 128)
        {
            return (uint)(c - '0') <= '9' - '0'
                || (uint)(c - 'a') <= 'z' - 'a'
                || (uint)(c - 'A') <= 'Z' - 'A';
        }

        return CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.UppercaseLetter
            or UnicodeCategory.LowercaseLetter
            or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter
            or UnicodeCategory.OtherLetter
            or UnicodeCategory.DecimalDigitNumber
            or UnicodeCategory.LetterNumber
            or UnicodeCategory.OtherNumber;
    }
}
