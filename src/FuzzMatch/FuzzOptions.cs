namespace FuzzMatch;

/// <summary>
/// Options controlling how <see cref="Fuzz"/> scorers treat their inputs.
/// </summary>
public sealed class FuzzOptions
{
    /// <summary>
    /// The default options: both strings are preprocessed with <see cref="FuzzMatch.Process.Default(string)"/>
    /// (lowercase, non-alphanumeric characters replaced by spaces, ends trimmed) before scoring.
    /// </summary>
    public static FuzzOptions Default { get; } = new();

    /// <summary>
    /// Compares the strings exactly as given, with no preprocessing.
    /// </summary>
    public static FuzzOptions Raw { get; } = new() { Processor = null };

    /// <summary>
    /// The preprocessing function applied to both strings before scoring, or null for none.
    /// Defaults to <see cref="FuzzMatch.Process.Default(string)"/>.
    /// </summary>
    public Func<string, string>? Processor { get; init; } = FuzzMatch.Process.Default;
}
