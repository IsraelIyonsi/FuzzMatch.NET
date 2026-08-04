namespace FuzzMatch;

/// <summary>
/// A scoring function comparing two strings and returning a similarity between 0 and 100.
/// Implementations return 0 when the score falls below <paramref name="scoreCutoff"/>.
/// Every scorer on <see cref="Fuzz"/> matches this shape and can be passed by method group.
/// </summary>
/// <param name="s1">First string to compare.</param>
/// <param name="s2">Second string to compare.</param>
/// <param name="scoreCutoff">Minimum score between 0 and 100; scores below it collapse to 0.</param>
/// <returns>The similarity between 0 and 100.</returns>
public delegate double Scorer(string s1, string s2, double scoreCutoff);
