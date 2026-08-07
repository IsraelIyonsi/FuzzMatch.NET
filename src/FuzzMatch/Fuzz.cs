using FuzzMatch.Internal;

namespace FuzzMatch;

/// <summary>
/// Fuzzy string scorers with rapidfuzz semantics. Every scorer returns a similarity between
/// 0 (no match) and 100 (perfect match). By default both inputs are preprocessed with
/// <see cref="Process.Default(string)"/>; pass <see cref="FuzzOptions.Raw"/> to compare raw strings.
/// A non-zero <c>scoreCutoff</c> is a genuine optimization: the kernels stop early once the
/// cutoff is provably unreachable, and any score below the cutoff is returned as 0.
/// </summary>
public static class Fuzz
{
    private const double MinScoreCutoff = 0.0;
    private const double MaxScoreCutoff = 100.0;

    /// <summary>
    /// Normalized Indel similarity: how close the strings are under insertions and deletions only,
    /// calculated as <c>1 - distance / (len1 + len2)</c> and scaled to 0..100.
    /// </summary>
    public static double Ratio(string s1, string s2, double scoreCutoff = 0.0) =>
        Ratio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="Ratio(string, string, double)"/>
    public static double Ratio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.Ratio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// Best <see cref="Ratio(string, string, double)"/> over every alignment of the shorter string
    /// inside the longer one. Finds the optimal alignment for needles of any length.
    /// </summary>
    /// <remarks>
    /// Cost is <c>O(len1 * len2 * min(len1, len2))</c> because the shorter string is scored against
    /// every alignment window inside the longer one. This is unsuitable for very long inputs and can
    /// effectively hang on multi-thousand-character strings; keep partial scoring to short-to-moderate
    /// inputs or pre-trim long text before calling it.
    /// </remarks>
    public static double PartialRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        PartialRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="PartialRatio(string, string, double)"/>
    public static double PartialRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.PartialRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// Sorts the whitespace-separated tokens of both strings and scores the sorted strings
    /// with <see cref="Ratio(string, string, double)"/>. Word order stops mattering.
    /// </summary>
    public static double TokenSortRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        TokenSortRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="TokenSortRatio(string, string, double)"/>
    public static double TokenSortRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.TokenSortRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// Compares the unique tokens of both strings, ignoring duplicated words and rewarding
    /// full containment: if one string's tokens are a subset of the other's the score is 100.
    /// </summary>
    public static double TokenSetRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        TokenSetRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="TokenSetRatio(string, string, double)"/>
    public static double TokenSetRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.TokenSetRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// The maximum of <see cref="TokenSortRatio(string, string, double)"/> and
    /// <see cref="TokenSetRatio(string, string, double)"/>.
    /// </summary>
    public static double TokenRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        TokenRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="TokenRatio(string, string, double)"/>
    public static double TokenRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.TokenRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// <see cref="PartialRatio(string, string, double)"/> over the token-sorted strings.
    /// </summary>
    public static double PartialTokenSortRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        PartialTokenSortRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="PartialTokenSortRatio(string, string, double)"/>
    public static double PartialTokenSortRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.PartialTokenSortRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// <see cref="PartialRatio(string, string, double)"/> over the unique tokens of both strings;
    /// any shared token scores 100.
    /// </summary>
    public static double PartialTokenSetRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        PartialTokenSetRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="PartialTokenSetRatio(string, string, double)"/>
    public static double PartialTokenSetRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.PartialTokenSetRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// The maximum of <see cref="PartialTokenSortRatio(string, string, double)"/> and
    /// <see cref="PartialTokenSetRatio(string, string, double)"/>.
    /// </summary>
    public static double PartialTokenRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        PartialTokenRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="PartialTokenRatio(string, string, double)"/>
    public static double PartialTokenRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.PartialTokenRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// Weighted composite of the other scorers, following rapidfuzz's WRatio: for strings of
    /// similar length it combines <see cref="Ratio(string, string, double)"/> with the token
    /// scorers scaled by 0.95; when one string is much longer the partial scorers join in,
    /// scaled by 0.9 (length ratio up to 8) or 0.6 (beyond). The recommended default scorer.
    /// Returns 0 when either string is empty after preprocessing.
    /// </summary>
    /// <remarks>
    /// When the length branch pulls in the partial scorers this inherits
    /// <see cref="PartialRatio(string, string, double)"/>'s <c>O(len1 * len2 * min(len1, len2))</c>
    /// cost and is likewise unsuitable for very long inputs.
    /// </remarks>
    public static double WRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        WRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="WRatio(string, string, double)"/>
    public static double WRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.WRatio(s1, s2, scoreCutoff);
    }

    /// <summary>
    /// <see cref="Ratio(string, string, double)"/> with one difference: comparing strings that are
    /// empty after preprocessing returns 0 instead of 100.
    /// </summary>
    public static double QRatio(string s1, string s2, double scoreCutoff = 0.0) =>
        QRatio(s1, s2, FuzzOptions.Default, scoreCutoff);

    /// <inheritdoc cref="QRatio(string, string, double)"/>
    public static double QRatio(string s1, string s2, FuzzOptions options, double scoreCutoff = 0.0)
    {
        Prepare(ref s1, ref s2, options, scoreCutoff);
        return FuzzEngine.QRatio(s1, s2, scoreCutoff);
    }

    private static void Prepare(ref string s1, ref string s2, FuzzOptions options, double scoreCutoff)
    {
        ArgumentNullException.ThrowIfNull(s1);
        ArgumentNullException.ThrowIfNull(s2);
        ArgumentNullException.ThrowIfNull(options);
        if (scoreCutoff is < MinScoreCutoff or > MaxScoreCutoff || double.IsNaN(scoreCutoff))
        {
            throw new ArgumentOutOfRangeException(
                nameof(scoreCutoff), scoreCutoff, "scoreCutoff must be between 0 and 100.");
        }

        Func<string, string>? processor = options.Processor;
        if (processor is null)
        {
            return;
        }

        s1 = processor(s1) ?? throw new InvalidOperationException("The processor returned null.");
        s2 = processor(s2) ?? throw new InvalidOperationException("The processor returned null.");
    }
}
